from pathlib import Path
import urllib.request as http, urllib.error, json, concurrent.futures
owner=(Path.home()/'.config/starguide/keys/owner').read_text().strip()
def call(op,token=owner,status=200,**body):
    mcp=op=="mcp"
    path='mcp' if mcp else 'api/v1/'+op
    if not mcp: body.setdefault("project","test")
    req=http.Request("http://127.0.0.1:5189/"+path,json.dumps(body).encode(),headers={"Content-Type":"application/json","Authorization":"Bearer "+token,"Accept":"application/json, text/event-stream"})
    try:
        with http.urlopen(req,timeout=20) as res:
            assert res.status==status
            data=res.read().decode()
            if data.startswith("event:") or data.startswith("data:"):
                data=next(l[5:] for l in data.splitlines() if l.startswith('data:'))
            return json.loads(data)
    except urllib.error.HTTPError as ex:
        assert ex.code==status,(op,ex.code,ex.read()[:100])
def pair(client,project="test"):
    code=call("devices_pair",client=client,bot="test",name=client,project=project)["code"]
    device=call("pair",code=code)
    call("pair",code=code,status=401)
    return device["token"],device["device"]["id"]
a,aid=pair("codex")
b,bid=pair("grok")
c,cid=pair("claude","separate")
call("audit_list",a,status=403)
call("agents_list","bad",401)
call("secrets_put",name="demo",value="TestSecretValue_1234")
request=call("secrets_request",a,name="demo",purpose="work")[0]["id"]
call("approvals_decide",id=request,allow=True)
assert not call("secrets_request",b,name="demo",id=request)
assert call("secrets_request",a,name="demo",id=request)["value"]=="TestSecretValue_1234"
assert call("secrets_request",a,name="demo",id=request)[0]["status"]=="used"
call("policies_set",device=aid,name="demo",mode="allow")
assert "value" in call("secrets_request",a,name="demo")
call("policies_set",device=aid,name="demo",mode="deny")
call("secrets_request",a,403,name="demo")
call("secrets_use",a,403,name="demo",operation="github_identity")
call("policies_set",device=aid,name="demo",mode="use_only")
call("secrets_use",a,403,name="demo",operation="github_identity")
call("secrets_request",a,403,name="demo")
print("Identity, approvals and policies OK")
e=call("skills_publish",a,name="deploy",version="1.0.0",body={"instructions":"make"})[0]
assert not call("skills_search",b)
call("entry_approve",id=e["id"])
assert call("skills_get",b,name="deploy")[0]["body"]["instructions"]=="make"
assert not call("skills_search",c)
for i in range(2):
    result=call("sessions_import",a,name="example",version="1",body={"text":"Zielone jabłko TestSecretValue_1234"})
    assert len(result)==1-i
data=call("sessions_search",b,query="jabłko")
assert data and "REDACTED" in data[0]["content"] and "TestSecretValue" not in str(data)
assert len(call("sessions_history",b,name="example"))==1
assert not call("sessions_history",b,name="example",offset=1)
call("tasks_submit",a,recipient="grok",text="check")
with concurrent.futures.ThreadPoolExecutor(2) as pool:
    tasks=sum(list(pool.map(lambda _:call("tasks_next",b),range(2))),[])
assert len(tasks)==1
assert call("tasks_complete",b,id=tasks[0]["id"],text="done")
print("Archive, search, redaction, isolation and task locking OK")
rpc=dict(jsonrpc="2.0",id=1)
res=call("mcp",a,method="initialize",params=dict(protocolVersion="2025-06-18",capabilities={},clientInfo=dict(name="test",version="1")),**rpc)
assert "result" in res,res
tools=call("mcp",a,method="tools/list",**rpc)["result"]["tools"]
assert len(tools)>=20
result=call("mcp",a,method="tools/call",params={"name":"skills_get","arguments":{"name":"deploy"}},**rpc)
assert "make" in str(result),result
resource=call("mcp",a,method="resources/read",params={"uri":"starguide://skills/deploy/1.0.0"},**rpc)
assert "make" in str(resource),resource
call("devices_revoke",id=aid)
call("agents_list",a,401)
print("MCP initialize/list/call and revocation OK")
