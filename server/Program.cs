using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Net.WebSockets;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Diagnostics;
using ModelContextProtocol.Server;
using OpenTelemetry.Trace;
using OpenTelemetry.Resources;

var builder=WebApplication.CreateBuilder(args);
var started=System.Diagnostics.Stopwatch.GetTimestamp();
var publicStatus=builder.Configuration.GetValue<bool>("SG_PUBLIC_STATUS");
using var modelProbe=new HttpClient {Timeout=TimeSpan.FromSeconds(2)};
var tracing=!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT"));
if(tracing)
    builder.Services.AddOpenTelemetry().ConfigureResource(r=>r.AddService("starguide"))
        .WithTracing(t=>t.AddAspNetCoreInstrumentation(o=>{
            o.Filter=c=>c.Request.Path.StartsWithSegments("/api") || c.Request.Path.StartsWithSegments("/mcp");
        }).AddOtlpExporter());
builder.Services.AddSingleton<Store>();
builder.Services.AddSingleton<Indexing>();
builder.Services.AddHostedService(s=>s.GetRequiredService<Indexing>());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Actions>();
builder.Services.AddOpenApi();
builder.Services.AddMcpServer().WithHttpTransport(o=>o.Stateless=true).WithTools<AgentTools>().WithResources<Resources>();
var app=builder.Build();
var db=app.Services.GetRequiredService<Store>();
await db.Init();
// Caddy terminates TLS and connects over loopback. Keep the default trusted proxies.
app.UseForwardedHeaders(new ForwardedHeadersOptions {
    ForwardedHeaders=Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
});
app.UseExceptionHandler(a=>a.Run(async ctx=>{
    var ex=ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    ctx.Response.StatusCode=ex switch {
        UnauthorizedAccessException=>403, Npgsql.PostgresException {SqlState:"23505"}=>409,
        ArgumentException or FormatException or InvalidOperationException=>400,_=>500};
    await ctx.Response.WriteAsJsonAsync(new {error=ctx.Response.StatusCode==400?"Invalid parameters":"Request rejected"});
}));
app.Use(async (ctx,next)=>{
    ctx.Response.Headers.CacheControl="no-store";
    ctx.Response.Headers["Content-Security-Policy"]="default-src 'self'; frame-ancestors 'none'; base-uri 'none'";
    if(ctx.Request.Headers.Origin.Count>0 && ctx.Request.Headers.Origin!=$"{ctx.Request.Scheme}://{ctx.Request.Host}"){
        ctx.Response.StatusCode=403;return;
    }
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets();
app.Use(async (ctx,next)=>{
    if(ctx.Request.Path=="/health" || ctx.Request.Path=="/api/v1/pair" || (publicStatus && ctx.Request.Path=="/status/data")){await next();return;}
    var auth=ctx.Request.Headers.Authorization.ToString();
    if(ctx.WebSockets.IsWebSocketRequest && ctx.WebSockets.WebSocketRequestedProtocols.Count==2)
        auth="Bearer "+ctx.WebSockets.WebSocketRequestedProtocols[1];
    if(!auth.StartsWith("Bearer ") || auth.Length<40){ctx.Response.StatusCode=401;return;}
    var hash=Store.Hash(auth[7..]);
    if(hash==db.Owner){
        if(ctx.Request.Path.StartsWithSegments("/mcp")){ctx.Response.StatusCode=403;return;}
        ctx.Items["identity"]=new JsonObject {["id"]="owner"};
    } else {
        var rows=await db.Query("update device set seen=now() where token=$1 and not revoked returning id,project,client,bot",hash);
        if(rows.Count==0){ctx.Response.StatusCode=401;return;}
        ctx.Items["identity"]=rows[0];
    }
    await next();
});
app.MapGet("/health",async ()=>new {database=(await db.Query("select 1")).Count==1});
if(publicStatus) app.MapGet("/status/data",async ()=>{
    bool model=false;
    if(Uri.TryCreate(builder.Configuration["SG_EMBED"],UriKind.Absolute,out var embed)){
        try {
            var tags=await modelProbe.GetFromJsonAsync<JsonObject>(new Uri(embed,"/api/tags"));
            model=tags?["models"]?.AsArray().Any(m=>m?["name"]?.ToString() is "bge-m3:latest" or "bge-m3")==true;
        } catch(Exception e) when(e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException) {}
    }
    var counts=await db.Query("""
        select (select count(*) from entry) entries,
               (select count(*) from job where status='pending') pending,
               (select count(*) from job where status='running') running,
               count(*) chunks, count(embedding) indexed from chunk
        """);
    // Public view omits project names, hostnames, tokens and conversation content.
    var clients=await db.Query("""
        select left(md5(id::text),8) ref,
               case when lower(client) in ('stardust','codex','grok','claude') then lower(client) else 'inny' end client,
               seen, coalesce(seen>now()-interval '2 minutes',false) active
        from device where not revoked and token is not null order by seen desc nulls last
        """);
    return new {counts=counts[0],clients,tracing,model,connections=Events.Clients.Count,
        uptime=(long)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds};
});
app.MapPost("/api/v1/pair",async (JsonObject data)=>{
    var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    var rows=await db.Query("update device set token=$1,pairing=null where pairing=$2 and expires>now() and not revoked returning id,project,client,bot",Store.Hash(token),Store.Hash(data.Required("code")));
    return rows.Count==1?Results.Ok(new {token,device=rows[0]}):Results.Unauthorized();
});
app.MapPost("/api/v1/{operation}",(string operation,JsonObject data,Actions service)=>service.Run(operation,data));
app.MapGet("/events",async (HttpContext ctx)=>{
    if(!ctx.WebSockets.IsWebSocketRequest){ctx.Response.StatusCode=400;return;}
    using var ws=await ctx.WebSockets.AcceptWebSocketAsync(ctx.WebSockets.WebSocketRequestedProtocols.Contains("sg")?"sg":null);
    var id=Guid.NewGuid();
    Events.Clients[id]=ws;
    try{while(ws.State==WebSocketState.Open) {
        var frame=await ws.ReceiveAsync(new ArraySegment<byte>(new byte[128]),ctx.RequestAborted);
        if(frame.MessageType==WebSocketMessageType.Close)break;
    }}finally{Events.Clients.TryRemove(id,out _);}
});
app.MapOpenApi();
app.MapMcp("/mcp");
app.Run();

static class Events {
    public static ConcurrentDictionary<Guid,WebSocket> Clients=new();
    static SemaphoreSlim gate=new(1);
    public static async Task Notify(){
        await gate.WaitAsync();
        try{
            foreach(var ws in Clients.Values)
                try{using var timeout=new CancellationTokenSource(500);
                    await ws.SendAsync("refresh"u8.ToArray().AsMemory(),WebSocketMessageType.Text,true,timeout.Token);}
                catch{ws.Abort();}
        } finally {gate.Release();}
    }
}
static class Fields {
    public static string Get(this JsonNode data,string key)=>data[key]?.ToString()??"";
    public static string Required(this JsonNode data,string key)=>data.Get(key).Trim() is {Length:>0} v?v:throw new ArgumentException(key);
}
