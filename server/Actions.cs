using System.Security.Cryptography;
using System.Text.Json.Nodes;

public class Actions(Store db,Indexing index,IHttpContextAccessor http) {
 public async Task<JsonNode> Run(string op,JsonObject data) {
    var who=(JsonNode)http.HttpContext!.Items["identity"]!;
    var actor=who.Required("id");
    bool owner=actor=="owner";
    string Need(string k)=>data.Required(k);
    var project=owner?Need("project"):who.Required("project");
    var client=who.Get("client");
    var name=data.Get("name").Trim();
    var id=data.Get("id");
    var kind=op.Split('_')[0];
    Task<JsonArray> Q(string sql,params object[] args)=>db.Query(sql,args);
    void Admin(){if(!owner)throw new UnauthorizedAccessException();}
    async Task<JsonArray> Audit(string action,string target)=>await Q("insert into audit(actor,action,target) values ($1,$2,$3)",actor,action,await db.Clean(target));
    async Task<JsonNode> Changed(JsonNode result){
        await Audit(op,id!=""?id:name);
        _=Events.Notify();
        return result;
    }
    switch(op){
    case "devices_pair":
        Admin();
        var code=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        await Q("insert into device(name,client,project,bot,pairing,expires) values ($1,$2,$3,$4,$5,now()+interval '10 minutes')",Need("name"),Need("client"),project,Need("bot"),Store.Hash(code));
        return await Changed(new JsonObject{["code"]=code});
    case "devices_revoke":
        Admin();
        return await Changed(await Q("update device set revoked=true,token=null,pairing=null where id=$1::uuid and project=$2 returning id",id,project));
    case "agents_list":
        return await Q("select id,name,client,bot,seen,seen>now()-interval '2 minutes' active from device where project=$1 and not revoked and token is not null",project);
    case "audit_list":
        Admin();return await Q("select * from audit order by id desc limit 100");
    case "overview":
        Admin();return await Q("select kind,count(*) total,count(*) filter(where not published) pending from entry where project=$1 group by kind",project);
    case "skills_publish":case "bots_publish":case "memory_store":case "memory_update":case "sessions_import":
        var body=data["body"]?.AsObject()??throw new ArgumentException();
        var version=data.Get("version");
        if(kind is "skills" or "bots"){
            body.Required("instructions");
            if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[a-z0-9][a-z0-9-]{0,62}$") ||
              !System.Text.RegularExpressions.Regex.IsMatch(version,@"^\d+\.\d+\.\d+$"))throw new ArgumentException();
        }
        if(kind=="sessions")version=Store.Hash(actor+Need("version"));
        if(version=="")version=Guid.NewGuid().ToString();
        if(op=="memory_update")body["previous"]=Need("id");
        var clean=await db.Scrub(body);
        var content=JsonNode.Parse(clean)!.Get("instructions");
        if(content=="")content=clean;
        var title=await db.Clean(Need("name"));
        var inserted=await Q("""
            with added as (
              insert into entry(project,kind,name,version,body,author,published)
              values ($1,$2,$3,$4,$5::jsonb,$6,$7) on conflict do nothing returning id),
            indexed as (insert into chunk(source,content)
              select id,substring($8::text from n for 1800) from added,generate_series(1,length($8::text),1600) n)
            select id from added
            """,project,kind,title,version,clean,actor,owner||kind is "sessions" or "memory",title+" "+content);
        if(inserted.Count==0 && kind!="sessions")throw new ArgumentException();
        return await Changed(inserted);
    case "entry_approve":
        Admin();return await Changed(await Q("update entry set published=true where project=$1 and id=$2::uuid returning id",project,id));
    case "entry_delete":
        Admin();return await Changed(await Q("delete from entry where project=$1 and id=$2::uuid returning id",project,id));
    case "sessions_grouped":
        Admin();
        return await Q("""
            select name,count(*) total,max(created) created,
              (array_agg(left(body->>'text',1200) order by case when body->>'number' ~ '^[0-9]{1,12}$' then (body->>'number')::bigint end)
               filter(where body->>'text' like '%"role":"user"%'
                 and body->>'text' not like '%<environment_context>%'
                 and body->>'text' not like '%<user_instructions>%'
                 and length(body->>'text')<=1200))[1] preview
            from entry where project=$1 and kind='sessions' and published
            group by name order by max(created) desc,name
            """,project);
    case "sessions_history":
        return await Q("""
            select id,author,created,body from entry where project=$1 and name=$2 and kind='sessions' and published
            order by case when body->>'number' ~ '^[0-9]{1,12}$' then (body->>'number')::bigint end,created,id
            limit 50 offset $3
            """,project,Need("name"),Math.Max(0,data["offset"]?.GetValue<int>()??0));
    case "skills_search":case "bots_list":case "memory_list":case "sessions_list":
        return await Q("""
            select id,name,version,author,created,published from entry where project=$1 and kind=$2
            and ($3 or published) and position(lower($4) in lower(name))>0 order by created desc,id limit 200 offset $5
            """,project,kind,owner,data.Get("query"),Math.Max(0,data["offset"]?.GetValue<int>()??0));
    case "skills_get":case "bots_get":case "sessions_read":case "memory_get":
        return await Q("""
            select * from entry where project=$1 and kind=$2 and ($3 or published)
            and (id::text=$4 or (name=$5 and ($6='' or version=$6))) order by created desc limit 1
            """,project,kind,owner,id,name,data.Get("version"));
    case "sessions_search":case "memory_search":case "context_get":
        return await index.Search(project,kind=="context"?"":kind,await db.Clean(data.Get("query")));
    case "secrets_put":
        Admin();Need("value");await db.Put(project,Need("name"),data.Get("value"));return await Changed(new JsonArray());
    case "secrets_list":
        return await Q("select name,max(version) version from secret where project=$1 group by name",project);
    case "policies_list":
        Admin();return await Q("select p.* from policy p join device d on d.id=p.device where d.project=$1",project);
    case "policies_set":
        Admin();
        return await Changed(await Q("""
            insert into policy(device,name,mode,until_at,allowed_operation)
            select id,$2,$3,nullif($4,'')::timestamptz,$6 from device where id=$1::uuid and project=$5 and not revoked
            on conflict(device,name) do update set mode=excluded.mode,until_at=excluded.until_at,allowed_operation=excluded.allowed_operation returning *
            """,Need("device"),Need("name"),Need("mode"),data.Get("until"),project,data.Get("allowed_operation")));
    case "approvals_list":
        Admin();return await Q("""
            select a.*,d.client,d.bot,d.name device_name from approval a join device d on a.device=d.id
            where d.project=$1 and a.status='pending' and a.expires>now() and not d.revoked
            """,project);
    case "approvals_decide":
        Admin();
        return await Changed(await Q("""
            update approval a set status=$2 from device d where a.id=$1::uuid and a.device=d.id and d.project=$3
            and status='pending' and a.expires>now() returning a.id,a.status
            """,id,data["allow"]?.GetValue<bool>()==true?"approved":"denied",project));
    case "secrets_use":
        if(owner || Need("operation")!="github_identity")throw new UnauthorizedAccessException();
        await Audit("secret.use.github_identity",Need("name"));
        var binding=await Q("""
            select s.* from secret s join policy p on p.device=$1::uuid and p.name=s.name
            where s.project=$2 and s.name=$3 and p.mode='use_only' and p.allowed_operation='github_identity'
              and (p.until_at is null or p.until_at>now()) order by s.version desc limit 1
            """,actor,project,name);
        if(binding.Count!=1)throw new UnauthorizedAccessException();
        using(var github=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(10)}){
            github.DefaultRequestHeaders.UserAgent.ParseAdd("StarGuide/0.1");
            github.DefaultRequestHeaders.Authorization=new("Bearer",Store.Reveal(binding[0]!));
            using var response=await github.GetAsync("https://api.github.com/user");
            if(!response.IsSuccessStatusCode)return new JsonObject{["status"]=(int)response.StatusCode};
            var user=await response.Content.ReadFromJsonAsync<JsonObject>();
            return new JsonObject{["login"]=user!.Get("login")};
        }
    case "secrets_request":
        if(owner)throw new UnauthorizedAccessException();
        await Audit("secret.request",Need("name"));
        var matches=await Q("""
            select s.*,coalesce(p.mode,'ask') mode from secret s
            left join policy p on p.device=$1::uuid and p.name=s.name and (p.until_at is null or p.until_at>now())
            where s.project=$2 and s.name=$3 order by version desc limit 1
            """,actor,project,name);
        var secret=matches.FirstOrDefault()??throw new UnauthorizedAccessException();
        var mode=secret.Get("mode");
        var ver=secret["version"]!.GetValue<int>();
        if(mode is "deny" or "use_only"){await Audit("secret.denied",name);throw new UnauthorizedAccessException();}
        if(mode!="allow"){
            if(id=="")return await Changed(await Q("insert into approval(device,name,version,purpose) values($1::uuid,$2,$3,$4) returning id,status,expires",actor,name,ver,await db.Clean(Need("purpose"))));
            var consumed=await Q("""
                update approval set status='used' where id=$1::uuid and device=$2::uuid and name=$3 and version=$4
                and expires>now() and status='approved' returning id
                """,id,actor,name,ver);
            if(consumed.Count==0)return await Q("select status,expires from approval where id=$1::uuid and device=$2::uuid and expires>now()",id,actor);
        }
        await Audit("secret.revealed",name);
        return new JsonObject{["value"]=Store.Reveal(secret)};
    case "tasks_submit":case "messages_send":
        return await Changed(await Q("insert into job(project,kind,sender,recipient,body) values($1,$2,$3,$4,$5) returning id,status",
            project,kind,actor,Need("recipient"),await db.Clean(Need("text"))));
    case "messages_read":case "tasks_status":
        return await Q("""
            select * from job where project=$1 and kind=$2 and ($3 or sender=$4 or recipient in ($4,$5) or worker=$4)
            and ($6='' or id::text=$6) order by created desc limit 100
            """,project,kind,owner,actor,client,id);
    case "tasks_next":
        if(owner)throw new UnauthorizedAccessException();
        await Q("update job set status='waiting_for_user' where project=$1 and status='running' and lease<now()",project);
        return await Changed(await Q("""
            update job set worker=$1,status='running',lease=now()+interval '30 minutes'
            where id=(select id from job where project=$2 and kind='tasks' and recipient in ($1,$3)
            and status='pending' order by created limit 1 for update skip locked) returning *
            """,actor,project,client));
    case "tasks_complete":
        return await Changed(await Q("""
            update job set result=$1,status=$2 where id=$3::uuid and worker=$4 and status='running' and lease>now() returning id,status
            """,await db.Clean(Need("text")),data.Get("status")=="failed"?"failed":"completed",id,actor));
    case "tasks_resolve":
        Admin();return await Changed(await Q("update job set status=$1,worker=null,lease=null where project=$2 and id=$3::uuid and status in ('waiting_for_user','running','pending') returning id,status",data.Get("status")=="pending"?"pending":"cancelled",project,id));
    default:throw new ArgumentException();
    }
 }
}
