from api import call
from pathlib import Path
import tempfile,subprocess,uuid,json
import os
exe=os.environ.get("DOTNET_WIN","dotnet.exe")
profile="smoke-"+uuid.uuid4().hex
def cli(command,*params,data=""):
    result=subprocess.run([exe,r".local\client\starguide.dll",command,profile,*params],input=data,capture_output=True,text=True,timeout=30)
    if result.returncode: raise RuntimeError(result.stderr[:450])
    return result
code=call("devices_pair",client="codex",bot="test",name=profile)["code"]
cli("pair","http://127.0.0.1:5189",data=code+"\n")
assert profile in cli("status").stdout
rpc=json.dumps(dict(jsonrpc="2.0",method="tools/list",id=2))
assert "skills_get" in cli("stdio",data=rpc+"\n").stdout
with tempfile.TemporaryDirectory(dir=".local") as tmp:
    path=Path(tmp)
    win=subprocess.check_output(["wslpath","-w",str(path.absolute())],text=True).strip()
    cli("sync",win)
    skill=path/".agents/skills/deploy/SKILL.md"
    assert "make" in skill.read_text()
    skill.write_text("local")
    assert "Conflict" in cli("sync",win).stderr
    assert skill.read_text()=="local"
    (path/"sample.jsonl").write_text('{"text":"abc"}\n{"text":"example"}\n')
    cli("import",win)
    cli("import",win)
    assert len(call("sessions_list",query="sample.jsonl"))==2
    for i,cwd in enumerate([win,win+"\\unrelated"]):
        events=[{"type":"session_meta","payload":{"cwd":cwd}},{"type":"response_item","payload":{"role":"user","content":"test"}}]
        (path/f"scoped{i}.jsonl").write_text("".join(json.dumps(ev)+"\n" for ev in events))
    cli("import",win,win)
    assert len(call("sessions_list",query="scoped0"))==1
    assert not call("sessions_list",query="scoped1")
print("Windows pairing, stdio, sync conflicts and import OK")
