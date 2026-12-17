import React,{useEffect,useState} from "react"
import {createRoot} from "react-dom/client"

const pages:Record<string,string>={overview:"Przegląd",agents_list:"Urządzenia",skills_search:"Skille",bots_list:"Boty",memory_list:"Pamięć",sessions_list:"Rozmowy",context_get:"Wyszukiwanie",tasks_status:"Zadania",messages_read:"Wiadomości",secrets_list:"Sejf",policies_list:"Reguły dostępu",approvals_list:"Zgody",audit_list:"Dziennik"}
function App(){
 const [token,login]=useState(""),[page,go]=useState("overview"),[project,setProject]=useState("StarGuide")
 const [rows,set]=useState<any[]>([]),[error,err]=useState(""),[code,pair]=useState(""),[query,search]=useState(""),[tick,refresh]=useState(0)
 const reload=()=>refresh(t=>t+1)
 const [offset,skip]=useState(0)
 useEffect(()=>skip(0),[page,project,query])
 async function api(op:string,args:any={}){
   const r=await fetch("/api/v1/"+op,{method:"POST",headers:{Authorization:"Bearer "+token,"Content-Type":"application/json"},body:JSON.stringify({...args,project})})
   if(r.status===401)login("")
   if(!r.ok)throw Error("Operacja odrzucona ("+r.status+"). Sprawdź dane i uprawnienia.")
   return r.json()
 }
 useEffect(()=>{
   if(!token)return
   const ws=new WebSocket(location.origin.replace(/^http/,"ws")+"/events",["sg",token])
   ws.onmessage=reload
   const timer=setInterval(reload,30000)
   return ()=>{ws.close();clearInterval(timer)}
 },[token])
 useEffect(()=>{
   if(!token)return
   let active=true
   api(page,{query,offset}).then(r=>{if(active)set(r)}).catch(e=>{if(active)err(e.message)})
   return ()=>{active=false}
 },[page,project,query,tick,token,offset])
 async function send(op:string,args:any){
   err("")
   try{
     if(typeof args.body==="string")args.body=JSON.parse(args.body)
     if(op==="policies_set"&&args.mode==="use_only"){
       if(!confirm("Zezwolić na użycie tego tokenu w api.github.com/user do sprawdzania loginu GitHub?"))return false
       args.allowed_operation="github_identity"
     }
     if(op==="policies_set"&&args.mode==="allow"&&!confirm("Zezwolić na stałe ujawnianie sekretu temu klientowi bez kolejnych pytań?"))return false
     const result=await api(op,args)
     if(result.code)pair(result.code)
     reload()
     return true
   }catch(e){err(String(e));return false}
 }
 function form(op:string,fields:string[],button:string){
   return <form className="card" onSubmit={async e=>{
     e.preventDefault();const f=e.currentTarget
     if(await send(op,Object.fromEntries(new FormData(f))))f.reset()
   }}>{fields.map(k=>k==="body"||k==="text"?<textarea key={k} required name={k} placeholder={k==="text"?"Treść":page==="memory_list"?'{"text":"Treść wpisu"}':'{"instructions":"Instrukcje"}'}/>:
    k==="mode"?<select key={k} name={k}><option>ask</option><option>deny</option><option>allow</option><option>use_only</option></select>:
    <input required key={k} name={k} type={k==="value"?"password":"text"} autoComplete="off" placeholder={({name:"Nazwa",device:"UUID urządzenia",recipient:"Klient lub UUID",client:"codex / claude / grok",bot:"Nazwa bota",version:"Wersja 1.0.0",value:"Tajna wartość"} as any)[k]}/>)}
    <button>{button}</button></form>
 }
 if(!token)return <article className="login"><h1>✦ StarGuide</h1><p>Prywatna przestrzeń agentów</p><form onSubmit={e=>{e.preventDefault();login(String(new FormData(e.currentTarget).get("token")).trim())}}><input type="password" name="token" autoComplete="off" placeholder="Klucz właściciela" required/><button>Otwórz panel</button></form><output>{error}</output></article>
 const kind=page.split("_")[0]
 const entry=["skills","bots","memory","sessions"].includes(kind)
 return <main><aside><h1><b>✦</b> StarGuide</h1>{Object.entries(pages).map(([id,title])=><button key={id} className={id===page?"active":""} onClick={()=>{go(id);set([]);search("");pair("");err("")}}>{title}</button>)}</aside>
 <section><header><form onSubmit={e=>{e.preventDefault();setProject(String(new FormData(e.currentTarget).get("p")));set([]);pair("");reload()}}><input name="p" required defaultValue={project}/><button>Zmień projekt</button></form><button onClick={()=>{login("");pair("");set([])}}>Wyloguj</button></header>
 <h2>{pages[page]} · {project}</h2><output>{error}</output>
 {page==="overview"&&<article><strong>Wspólna biblioteka</strong><p>Połącz pierwszego klienta w zakładce Urządzenia. Przypisz każdej aplikacji osobny kod.</p><small>Stan projektu według rodzaju zasobu</small></article>}
 {page==="agents_list"&&form("devices_pair",["name","client","bot"],"Wygeneruj kod")}
 {code&&<article>Kod jednorazowy na 10 minut <pre>{code}</pre><button onClick={()=>pair("")}>Ukryj</button></article>}
 {["skills","bots"].includes(kind)&&form(kind+"_publish",["name","version","body"],"Opublikuj wersję")}
 {kind==="memory"&&form("memory_store",["name","body"],"Dodaj wpis")}
 {kind==="tasks"&&form("tasks_submit",["recipient","text"],"Zleć zadanie")}
 {kind==="messages"&&form("messages_send",["recipient","text"],"Wyślij")}
 {kind==="secrets"&&form("secrets_put",["name","value"],"Zapisz nową wersję")}
 {kind==="policies"&&<><p>Domyślnie każdy odczyt wymaga zgody. Tryb allow ujawnia wartość klientowi i może przekazać ją dostawcy modelu. Tryb use_only blokuje ujawnienie.</p>{form("policies_set",["device","name","mode"],"Zapisz regułę")}</>}
 {(entry||kind==="context")&&<form onSubmit={e=>{e.preventDefault();search(String(new FormData(e.currentTarget).get("q")));reload()}}><input name="q" placeholder={entry?"Filtruj nazwy":"Szukaj w treści projektu"}/><button>Szukaj</button></form>}
 {rows.map((r,i)=><article key={r.id||i}><div className="row"><strong>{r.name||r.action||r.kind||r.recipient}</strong><small>{r.status||r.mode} {r.created&&new Date(r.created).toLocaleString()}</small></div>
 <pre>{JSON.stringify(r,null,2)}</pre><div className="row">
 {entry&&<button onClick={async()=>{try{const [detail]=await api(kind+(kind==="sessions"?"_read":"_get"),{id:r.id});set(rows.map(x=>x===r?detail:x))}catch(e){err(String(e))}}}>Pokaż treść</button>}
 {entry&&!r.published&&r.body&&<button onClick={()=>send("entry_approve",{id:r.id})}>Zatwierdź wersję</button>}
 {entry&&<button onClick={()=>confirm("Usunąć wpis i jego indeks?")&&send("entry_delete",{id:r.id})}>Usuń</button>}
 {kind==="agents"&&<button onClick={()=>confirm("Odłączyć klienta?")&&send("devices_revoke",{id:r.id})}>Odwołaj dostęp</button>}
 {kind==="approvals"&&[true,false].map(allow=><button key={String(allow)} onClick={()=>send("approvals_decide",{id:r.id,allow})}>{allow?"Zezwól raz":"Odmów"}</button>)}
 {kind==="tasks"&&["pending","running","waiting_for_user"].includes(r.status)&&<><button onClick={()=>send("tasks_resolve",{id:r.id})}>Anuluj</button><button onClick={()=>confirm("Ponowić zadanie?")&&send("tasks_resolve",{id:r.id,status:"pending"})}>Ponów</button></>}
 </div></article>)}
 {entry&&<div className="row">{offset>0&&<button onClick={()=>skip(offset-200)}>Poprzednie</button>}{rows.length===200&&<button onClick={()=>skip(offset+200)}>Następne</button>}</div>}
 {!rows.length&&<p>Brak wpisów.</p>}<footer>StarGuide · lokalny serwer</footer></section></main>
}
createRoot(document.getElementById("root")!).render(<App/>)
