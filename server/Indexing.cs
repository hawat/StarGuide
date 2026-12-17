using System.Text.Json.Nodes;

public class Indexing(Store db, ILogger<Indexing> log):BackgroundService {
    static readonly HttpClient http=new(){Timeout=TimeSpan.FromSeconds(45)};
    static readonly string? endpoint=Environment.GetEnvironmentVariable("SG_EMBED");
    async Task<string> Vector(string text,CancellationToken ct){
        using var r=await http.PostAsJsonAsync(endpoint,new {model="bge-m3",input=text},ct);
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<JsonObject>(ct))!["embeddings"]![0]!.ToJsonString();
    }
    protected override async Task ExecuteAsync(CancellationToken ct){
        if(endpoint==null)return;
        while(!ct.IsCancellationRequested){
            try{
                var batch=await db.Query("select id,content from chunk where embedding is null order by id limit 16");
                foreach(var c in batch)await db.Query("update chunk set embedding=$1::vector where id=$2",await Vector(c!.Get("content"),ct),c!["id"]!.GetValue<long>());
                if(batch.Count==0)await Task.Delay(3000,ct);
            }catch(Exception) when(!ct.IsCancellationRequested){
                log.LogWarning("Indexing delayed; retrying in 30 seconds");
                await Task.Delay(30000,ct);
            }
        }
    }
    public async Task<JsonArray> Search(string project,string kind,string query){
        string v="";
        if(endpoint!=null && query.Length>0)try{
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(6));
            v=await Vector(query,timeout.Token);
        }catch{log.LogWarning("Using lexical search");}
        return await db.Query("""
            with pool as not materialized (
              select e.id,e.name,e.kind,e.created,c.content,c.ts,c.embedding,c.id cid from entry e join chunk c on c.source=e.id
              where e.project=$1 and e.published and ($2='' or e.kind=$2) and e.kind in ('sessions','memory','skills','bots')),
            lexical as (
              select cid,row_number() over(order by ts_rank(ts,websearch_to_tsquery('simple',$3)) desc,created desc) r
              from pool where $3='' or ts @@ websearch_to_tsquery('simple',$3) limit 60),
            tri as (
              select cid,row_number() over(order by similarity(content,$3) desc) r
              from pool where $3<>'' and (content % $3 or position(lower($3) in lower(content))>0) limit 60),
            sem as (
              select cid,row_number() over(order by embedding <=> nullif($4,'')::vector) r
              from pool where $4<>'' and embedding is not null limit 60)
            select id,name,kind,created,content,coalesce(1.0/(60+l.r),0)+coalesce(1.0/(60+t.r),0)+coalesce(1.0/(60+s.r),0) score
            from pool left join lexical l using(cid) left join tri t using(cid) left join sem s using(cid)
            where coalesce(l.r,t.r,s.r) is not null order by score desc,created desc limit 12
            """,project,kind,query,v);
    }
}
