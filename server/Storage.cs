using Npgsql;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;

public sealed class Store {
    readonly NpgsqlDataSource db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("SG_DB")!);
    static readonly byte[] master = Convert.FromHexString(File.ReadAllText("/keys/master").Trim());
    public readonly string Owner = Hash(File.ReadAllText("/keys/owner").Trim());
    public static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    public async Task<JsonArray> Query(string sql, params object[] args) {
        await using var cmd = db.CreateCommand(sql);
        foreach(var value in args) cmd.Parameters.Add(new NpgsqlParameter {Value=value});
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new JsonArray();
        while(await reader.ReadAsync()){
            var row = new JsonObject();
            for(int i=0;i<reader.FieldCount;i++)
                row[reader.GetName(i)] = reader.IsDBNull(i)?null: reader.GetDataTypeName(i)=="jsonb"
                    ? JsonNode.Parse(reader.GetString(i)) : System.Text.Json.JsonSerializer.SerializeToNode(reader.GetValue(i));
            rows.Add(row);
        }
        return rows;
    }
    public async Task Init() {
        using var r=new StreamReader(typeof(Store).Assembly.GetManifestResourceStream("Server.schema.sql")!);
        await Query(await r.ReadToEndAsync());
    }
    static string Seal(byte[] key,byte[] data,byte[] aad){
        var b=new byte[28+data.Length];
        RandomNumberGenerator.Fill(b.AsSpan(0,12));
        using var aes=new AesGcm(key,16);
        aes.Encrypt(b.AsSpan(0,12),data,b.AsSpan(28),b.AsSpan(12,16),aad);
        return Convert.ToBase64String(b);
    }
    static byte[] Open(byte[] key,string value,byte[] aad){
        var b=Convert.FromBase64String(value);
        var data=new byte[b.Length-28];
        using var aes=new AesGcm(key,16);
        aes.Decrypt(b.AsSpan(0,12),b.AsSpan(28),b.AsSpan(12,16),data,aad);
        return data;
    }
    public async Task Put(string project,string name,string value){
        var key=RandomNumberGenerator.GetBytes(32);
        var aad=Encoding.UTF8.GetBytes(project+"\0"+name);
        await Query("insert into secret select $1,$2,coalesce(max(version),0)+1,$3,$4 from secret where project=$1 and name=$2",
          project,name,Seal(key,Encoding.UTF8.GetBytes(value),aad),Seal(master,key,aad));
    }
    public static string Reveal(JsonNode row){
        var aad=Encoding.UTF8.GetBytes(row["project"]+"\0"+row["name"]);
        return Encoding.UTF8.GetString(Open(Open(master,row["wrapped"]!.ToString(),aad),row["ciphertext"]!.ToString(),aad));
    }
    public async Task<string> Scrub(JsonObject body){
        var values=await Query("select * from secret");
        JsonNode? Walk(JsonNode? n){
            if(n is JsonObject o){
                var result=new JsonObject();
                foreach(var (key,val) in o) result[Mask(key,values)]=Walk(val);
                return result;
            }
            if(n is JsonArray a)return new JsonArray(a.Select(Walk).ToArray());
            if(n is JsonValue v && v.TryGetValue<string>(out var s))return Mask(s,values);
            return n?.DeepClone();
        }
        return Walk(body)!.ToJsonString(new System.Text.Json.JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
    }
    public async Task<string> Clean(string text)=>text==""?"":Mask(text,await Query("select * from secret"));
    static string Mask(string text,JsonArray values){
        foreach(var row in values){
            var secret=Reveal(row!);
            text=text.Replace(secret,"[REDACTED]").Replace(System.Text.Json.JsonEncodedText.Encode(secret).ToString(),"[REDACTED]");
        }
        return System.Text.RegularExpressions.Regex.Replace(text,@"(?i)(bearer\s+|sk-|ghp_|AKIA)[a-z0-9._-]{12,}","[REDACTED]");
    }
}
