using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Diagnostics;
using ZstdSharp;

Console.InputEncoding=new UTF8Encoding(false);
Console.OutputEncoding=new UTF8Encoding(false);
if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Windows DPAPI required");
if(args.Length<2){
    Console.WriteLine("starguide <pair|setup|stdio|status|sync|import|watch> <profile> [URL or path]");
    return;
}
var profile=args[1];
if(!Regex.IsMatch(profile,"^[a-zA-Z0-9_-]+$"))throw new ArgumentException();
var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StarGuide",profile);
Directory.CreateDirectory(root);
var path=Path.Combine(root,"device.bin");
var handler=new SocketsHttpHandler{AllowAutoRedirect=false};
var caPath=Path.Combine(root,"ca.crt");
if(File.Exists(caPath)){
    handler.SslOptions.CertificateChainPolicy=new X509ChainPolicy {
        TrustMode=X509ChainTrustMode.CustomRootTrust,
        CustomTrustStore={X509Certificate2.CreateFromPem(File.ReadAllText(caPath))},
        ApplicationPolicy={new Oid("1.3.6.1.5.5.7.3.1")},
        RevocationMode=X509RevocationMode.NoCheck
    };
}
using var api=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(2)};
if(args[0]=="pair"){
    if(File.Exists(path))throw new IOException("Profile exists");
    var url=new Uri(args.ElementAtOrDefault(2)??"http://127.0.0.1:5188");
    if(url.Scheme!="https" && !(url.IsLoopback && url.Scheme=="http"))throw new ArgumentException();
    Console.Error.WriteLine("Pairing code:");
    var code="";
    if(Console.IsInputRedirected)code=Console.ReadLine()!.Trim();
    else while(true){
        var key=Console.ReadKey(true);
        if(key.Key==ConsoleKey.Enter)break;
        if(key.Key==ConsoleKey.Backspace){if(code.Length>0)code=code[..^1];}
        else if(!char.IsControl(key.KeyChar))code+=key.KeyChar;
    }
    using var response=await api.PostAsJsonAsync(new Uri(url,"/api/v1/pair"),new {code});
    response.EnsureSuccessStatusCode();
    var config=await response.Content.ReadFromJsonAsync<JsonObject>();
    config!["url"]=url.ToString();
    File.WriteAllBytes(path,ProtectedData.Protect(Encoding.UTF8.GetBytes(config.ToJsonString()),null,DataProtectionScope.CurrentUser));
    Console.WriteLine(config["device"]);
    return;
}
var cfg=JsonNode.Parse(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser))!;
api.BaseAddress=new Uri(cfg["url"]!.ToString());
api.DefaultRequestHeaders.Authorization=new("Bearer",cfg["token"]!.ToString());
var client=cfg["device"]!["client"]!.ToString();
var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
async Task<JsonArray> Call(string op,object body){
    using var r=await api.PostAsJsonAsync("/api/v1/"+op,body);
    r.EnsureSuccessStatusCode();
    return (await r.Content.ReadFromJsonAsync<JsonArray>())!;
}
switch(args[0]){
case "status":Console.WriteLine(await Call("agents_list",new {}));break;
case "setup":
    string configFile=client switch{"codex"=>".codex/config.toml","grok"=>".grok/config.toml","claude"=>".claude.json",_=>throw new ArgumentException()};
    var src=Path.Combine(home,configFile);
    if(File.Exists(src))File.Copy(src,src+".sg-"+DateTime.UtcNow.Ticks+".bak");
    var proc=new ProcessStartInfo(client){UseShellExecute=false};
    string[] command=client switch{
        "claude"=>["mcp","add","--scope","user","starguide-"+profile,"--"],
        "codex"=>["mcp","add","starguide-"+profile,"--"],
        _=>["mcp","add","starguide-"+profile,"--"]};
    foreach(var s in command)proc.ArgumentList.Add(s);
    proc.ArgumentList.Add(Environment.ProcessPath!);
    if(Path.GetFileNameWithoutExtension(Environment.ProcessPath)!.Equals("dotnet",StringComparison.OrdinalIgnoreCase))
        proc.ArgumentList.Add(typeof(Program).Assembly.Location);
    proc.ArgumentList.Add("stdio");
    proc.ArgumentList.Add(profile);
    using(var p=Process.Start(proc)!){await p.WaitForExitAsync();Environment.ExitCode=p.ExitCode;}
    break;
case "stdio":
    api.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream");
    if(args.Length==4) _=Task.Run(async ()=>{
        var area=Path.GetFullPath(args[2]);
        var logs=Path.Combine(home,"."+client,client=="claude"?"projects":"sessions");
        if(args[3]!="--project-history"||!Directory.Exists(logs))return;
        using var guard=new Semaphore(1,1,"Local\\StarGuide-"+profile);
        if(!guard.WaitOne(0))return;
        try{
            while(true){
                try{
                    foreach(var log in Directory.EnumerateFiles(logs,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint})){
                        if(!log.EndsWith(".jsonl")&&!log.EndsWith(".zst"))continue;
                        try{await Import(log,area);}catch(Exception ex){Console.Error.WriteLine("History: "+ex.GetType().Name);}
                    }
                    await Call("agents_list",new {});
                }catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name);}
                await Task.Delay(60000);
            }
        }finally{guard.Release();}
    });
    while(await Console.In.ReadLineAsync() is string line){
        JsonNode? rpc=null;
        try{
            rpc=JsonNode.Parse(line);
            using var r=await api.PostAsync("/mcp",new StringContent(line,Encoding.UTF8,"application/json"));
            r.EnsureSuccessStatusCode();
            if(rpc?["id"]==null)continue;
            var raw=await r.Content.ReadAsStringAsync();
            if(r.Content.Headers.ContentType?.MediaType=="text/event-stream")
                raw=raw.Split('\n').Last(x=>x.StartsWith("data:"))[5..];
            Console.WriteLine(JsonNode.Parse(raw)!.ToJsonString());
        }catch{
            if(rpc?["id"]!=null)Console.WriteLine(JsonSerializer.Serialize(new {jsonrpc="2.0",id=rpc["id"],error=new {code=-32603,message="StarGuide request failed"}}));
        }
    }
    break;
case "sync":
    var target=Path.GetFullPath(args[2]);
    var folder=client switch{"claude"=>".claude","grok"=>args.Contains("--desktop")?".cursor":".grok","codex"=>".codex",_=>throw new ArgumentException()};
    var manifest=Path.Combine(root,"sync.json");
    var hashes=File.Exists(manifest)?JsonNode.Parse(File.ReadAllText(manifest))!.AsObject():new JsonObject();
    foreach(var kind in new[]{"skills","bots"}){
        var list=new List<JsonNode?>();
        while(true){
            var batch=await Call(kind=="skills"?"skills_search":"bots_list",new {offset=list.Count});
            list.AddRange(batch);
            if(batch.Count<200)break;
        }
        foreach(var row in list.DistinctBy(x=>x!["name"]!.ToString())){
            var item=(await Call(kind+"_get",new {id=row!["id"]}))[0]!;
            string name=item["name"]!.ToString(),desc=item["body"]?["description"]?.ToString()??name;
            var body=item["body"]!;
            if(body["requires"]!=null||body["secrets"]!=null||body["tools"]!=null||body["memory"]!=null){
                Console.Error.WriteLine("Unsupported permissions: "+name);continue;
            }
            var instructions=body["instructions"]!.ToString();
            var md=$"---\nname: {name}\ndescription: {JsonSerializer.Serialize(desc)}\n---\n{instructions}\n";
            if(kind=="skills"){
                var dir=Path.Combine(client=="codex"?".agents":folder,"skills",name);
                var files=new Dictionary<string,string>{{"SKILL.md",md}};
                if(body["files"] is JsonObject extras)foreach(var f in extras){
                    if(!Regex.IsMatch(f.Key,@"^(scripts|references|templates)/[a-zA-Z0-9_.-]+$")||f.Key.EndsWith('.'))throw new ArgumentException();
                    files.Add(f.Key,f.Value!.GetValue<string>());
                }
                Install(dir,files);
            }else{
                string file=name+(client=="codex"?".toml":".md");
                var text=client=="codex"?$"name = \"{name}\"\ndescription = {JsonSerializer.Serialize(desc)}\ndeveloper_instructions = {JsonSerializer.Serialize(instructions)}\n":md;
                Install(Path.Combine(folder,"agents"),new(){{file,text}});
            }
        }
    }
    void Install(string dir,Dictionary<string,string> files){
        var writes=new Dictionary<string,string>();
        foreach(var (f,text) in files){
            var dest=Path.GetFullPath(Path.Combine(target,dir,f));
            if(!dest.StartsWith(target+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException();
            for(var p=dest;p!=null;p=Path.GetDirectoryName(p))
                if((File.Exists(p)||Directory.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Symlink");
            if(File.Exists(dest)&&Hash(File.ReadAllText(dest))!=hashes[dest]?.ToString()){
                Console.Error.WriteLine("Conflict: "+dest);return;
            }
            writes[dest]=text;
        }
        foreach(var (dest,text) in writes){
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllText(dest,text);hashes[dest]=Hash(text);
        }
        File.WriteAllText(manifest,hashes.ToJsonString());
    }
    break;
case "import":case "watch":
    var source=Path.GetFullPath(args[2]);
    do{
        try{
            var files=File.Exists(source)?[source]:Directory.EnumerateFiles(source,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint});
            foreach(var file in files.Where(f=>f.EndsWith(".jsonl")||f.EndsWith(".zst")||f.EndsWith(".md"))){
                try{await Import(file,args.Length==4?Path.GetFullPath(args[3]):null);}
                catch(Exception e){Console.Error.WriteLine("Skipped "+Path.GetFileName(file)+": "+e.GetType().Name);Environment.ExitCode=1;}
            }
            if(args[0]=="watch"){
                var jobs=await Call("tasks_status",new {});
                Console.Error.WriteLine($"{DateTime.Now} pending: {jobs.Count(j=>j!["status"]!.ToString()=="pending")}");
            }
        }catch(Exception e) when(args[0]=="watch"){Console.Error.WriteLine(e.GetType().Name);}
        if(args[0]=="watch")await Task.Delay(30000);
    }while(args[0]=="watch");
    break;
default:throw new ArgumentException();
}
async Task Import(string file,string? area=null){
    var session=Path.GetFileName(file).Replace(".zst","");
    if(client=="grok")session=new DirectoryInfo(Path.GetDirectoryName(file)!).Name+"/"+session;
    var checkpoint=Path.Combine(root,Hash(Path.GetFullPath(file)+area)+".offset");
    var info=new FileInfo(file);
    long skip=0;
    if(File.Exists(checkpoint)){
        var state=File.ReadAllLines(checkpoint);
        if(info.Length.ToString()==state[0]&&info.LastWriteTimeUtc.Ticks.ToString()==state[1])return;
        if(info.Length>long.Parse(state[0])&&!file.EndsWith(".md"))skip=long.Parse(state[2]);
    }
    await using var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
    using Stream stream=file.EndsWith(".zst")?new DecompressionStream(fs):fs;
    using var reader=new StreamReader(stream);
    int number=0;
    bool markdown=file.EndsWith(".md");
    if(markdown && area!=null)return;
    var pending=new Queue<string>();
    if(area!=null){
        string? cwd=null;
        if(client=="grok"){
            if(Path.GetFileName(file)!="chat_history.jsonl")return;
            var meta=Path.Combine(Path.GetDirectoryName(file)!,"prompt_context.json");
            if(File.Exists(meta))cwd=JsonNode.Parse(await File.ReadAllTextAsync(meta))?["working_directory"]?.ToString();
        }else{
            while(cwd==null && pending.Count<32 && await reader.ReadLineAsync() is string line0){
                pending.Enqueue(line0);
                var meta=JsonNode.Parse(line0) as JsonObject;
                cwd=client=="codex"?(meta?["payload"] as JsonObject)?["cwd"]?.ToString():meta?["cwd"]?.ToString();
            }
        }
        if(string.IsNullOrEmpty(cwd)||!Path.IsPathFullyQualified(cwd)||
            !Path.TrimEndingDirectorySeparator(Path.GetFullPath(cwd)).Equals(Path.TrimEndingDirectorySeparator(area),StringComparison.OrdinalIgnoreCase))return;
    }
    while((pending.Count>0?pending.Dequeue():markdown?(number==0?await reader.ReadToEndAsync():null):await reader.ReadLineAsync()) is string line){
        if(++number<=skip||string.IsNullOrWhiteSpace(line))continue;
        if(!markdown){
            var ev=JsonNode.Parse(line) as JsonObject;
            var type=ev?["type"]?.ToString();
            if(type is "reasoning" or "system" or "session_meta" or "turn_context" || (ev?["payload"] as JsonObject)?["type"]?.ToString()=="reasoning")continue;
            if(area!=null && client=="codex" && (type!="response_item" || (ev?["payload"] as JsonObject)?["role"]?.ToString() is "system" or "developer"))continue;
            if(area!=null && client=="claude" && type is not ("user" or "assistant"))continue;
        }
        var text=Regex.Replace(line,@"(?i)(bearer\s+|sk-|ghp_|AKIA)[a-z0-9._-]{12,}","[REDACTED]");
        text=Regex.Replace(text,"(?i)(password|api[_-]?key|access_token|secret)\"?\\s*[:=]\\s*\"?[^\"\\s,}]+","$1=[REDACTED]");
        var version=Hash(session+"#"+number+":"+text);
        text=Regex.Replace(text,@"(?i)\b(?:[a-f0-9]{48}|[a-f0-9]{64})\b","[REDACTED]");
        await Call("sessions_import",new {name=session,version,body=new {number,text}});
        File.WriteAllLines(checkpoint,["0","0",number.ToString()]);
    }
    File.WriteAllLines(checkpoint,[info.Length.ToString(),info.LastWriteTimeUtc.Ticks.ToString(),number.ToString()]);
}
static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
