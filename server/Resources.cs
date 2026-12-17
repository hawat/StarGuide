using ModelContextProtocol.Server;
using System.Text.Json.Nodes;

[McpServerResourceType]
public class Resources(Actions service){
    async Task<string> Read(string operation,JsonObject data) =>
        (await service.Run(operation,data)).ToJsonString();

    [McpServerResource(UriTemplate="starguide://skills/{name}/{version}",MimeType="application/json")]
    public Task<string> Skill(string name,string version)=>Read("skills_get",new(){["name"]=name,["version"]=version});

    [McpServerResource(UriTemplate="starguide://bots/{name}",MimeType="application/json")]
    public Task<string> Bot(string name)=>Read("bots_get",new(){["name"]=name});

    [McpServerResource(UriTemplate="starguide://sessions/{id}",MimeType="application/json")]
    public Task<string> Session(string id)=>Read("sessions_read",new(){["id"]=id});

    [McpServerResource(UriTemplate="starguide://tasks/{id}",MimeType="application/json")]
    public Task<string> TaskStatus(string id)=>Read("tasks_status",new(){["id"]=id});

    [McpServerResource(UriTemplate="starguide://memory/{id}",MimeType="application/json")]
    public Task<string> Memory(string id)=>Read("memory_get",new(){["id"]=id});
}
