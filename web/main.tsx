import React,{useEffect,useState} from "react"
import {createRoot} from "react-dom/client"
import {Orbit,LayoutDashboard,Monitor,Layers,Bot,Brain,MessagesSquare,Search,ListChecks,Mail,KeyRound,ShieldCheck,CheckCheck,History,Menu,LogOut,RefreshCw,ArrowRight,Plus,ChevronLeft,Copy,Trash2,X} from "lucide-react"

const nav={
 overview:["Przegląd",LayoutDashboard],agents_list:["Urządzenia",Monitor],sessions_grouped:["Rozmowy",MessagesSquare],context_get:["Wyszukiwanie",Search],
 skills_search:["Skille",Layers],bots_list:["Boty",Bot],memory_list:["Pamięć",Brain],tasks_status:["Zadania",ListChecks],messages_read:["Wiadomości",Mail],
 secrets_list:["Sejf",KeyRound],policies_list:["Reguły dostępu",ShieldCheck],approvals_list:["Zgody",CheckCheck],audit_list:["Dziennik",History]
} as const
const labels:Record<string,string>={ask:"Pytaj o zgodę",deny:"Zablokuj",allow:"Zawsze zezwalaj",use_only:"Tylko sprawdzenie konta GitHub",pending:"Oczekuje",running:"W toku",waiting_for_user:"Wymaga reakcji",completed:"Zakończono",failed:"Błąd",cancelled:"Anulowano",name:"Nazwa",version:"Wersja",client:"Typ klienta",bot:"Bot",device:"Urządzenie",mode:"Dostęp",recipient:"Odbiorca",value:"Tajna wartość",text:"Treść",instructions:"Instrukcje",description:"Opis",owner:"Administrator",sessions:"Rozmowy",bots:"Boty",skills:"Skille",memory:"Pamięć",devices_pair:"Utworzono kod parowania",devices_revoke:"Cofnięto dostęp",sessions_import:"Import wpisu rozmowy",secrets_put:"Zapisano sekret",policies_set:"Zapisano regułę",entry_delete:"Usunięto wpis",entry_approve:"Zatwierdzono wpis",approvals_decide:"Decyzja o dostępie"}
const forms:Record<string,string[]>={
 agents:["devices_pair","Sparuj urządzenie","name","client","bot"],skills:["skills_publish","Opublikuj skill","name","version","description","instructions"],bots:["bots_publish","Opublikuj bota","name","version","description","instructions"],memory:["memory_store","Dodaj wpis","name","text"],tasks:["tasks_submit","Zleć zadanie","recipient","text"],messages:["messages_send","Wyślij wiadomość","recipient","text"],secrets:["secrets_put","Zapisz sekret","name","value"],policies:["policies_set","Zapisz regułę","device","name","mode"]}
const date=(v:string)=>v?new Date(v).toLocaleString("pl-PL",{day:"numeric",month:"short",year:"numeric",hour:"2-digit",minute:"2-digit"}):"Brak kontaktu"
const label=(s:string)=>labels[s]||s?.replaceAll("_"," ")
function parse(v:any){if(typeof v==="string"&&/^[{[]/.test(v.trim()))try{return JSON.parse(v)}catch{}return v}
function readable(input:any,depth=0):string{
 const v=parse(input)
 if(depth>10||v==null)return ""
 if(typeof v!=="object")return String(v)
 if(Array.isArray(v))return v.map(x=>readable(x,depth+1)).join("\n")
 if(v.type==="input_image"||v.type==="image")return "[Załącznik]"
 for(const key of ["payload","message","content","text","output","arguments"])if(v[key]!=null)return readable(v[key],depth+1)
 return Object.entries(v).map(([k,x])=>label(k)+" · "+readable(x,depth+1)).join("\n")
}
function title(r:any){
 const v=readable(r.preview).replace(/<environment_context>[\s\S]*?<\/environment_context>/g,"").trim()
 return v&&!v.startsWith("{")&&!v.startsWith("<")?v.slice(0,95):"Rozmowa · "+r.name.replace(/^rollout-/,"").slice(0,19).replace("T"," ")
}
function App(){
 const [token,login]=useState(""),[page,setPage]=useState<string>("overview"),[project,setProject]=useState("StarGuide")
 const [rows,set]=useState<any[]>([]),[error,err]=useState(""),[code,pair]=useState(""),[query,search]=useState(""),[tick,refresh]=useState(0)
 const [devices,agents]=useState<any[]>([]),[vault,secrets]=useState<any[]>([]),[threads,threadsSet]=useState<any[]>([]),[requests,approvals]=useState<any[]>([])
 const [offset,skip]=useState(0),[thread,open]=useState<any>(null),[menu,toggle]=useState(false),[adding,add]=useState(false),[loading,load]=useState(false),[busy,lock]=useState(false),[detail,show]=useState<any>(null),[notice,note]=useState("")
 const reload=()=>refresh(t=>t+1)
 const kind=page.split("_")[0],entry=["skills","bots","memory"].includes(kind)
 const [op,action,...fields]=forms[kind]||[]
 const who=(id:string)=>devices.find(d=>d.id===id)?.name||label(id)
 function go(id:string,t:any=null){
  setPage(id);open(t);set([]);skip(0);search("");pair("");err("");note("");show(null);toggle(false);add(false);reload()
 }
 async function api(op:string,args:any={}){
   const r=await fetch("/api/v1/"+op,{method:"POST",headers:{Authorization:"Bearer "+token,"Content-Type":"application/json"},body:JSON.stringify({...args,project})})
   if(r.status===401){login("");throw Error("Sprawdź klucz właściciela.")}
   if(!r.ok)throw Error(r.status===409?"Taka wersja już istnieje.":"Operacja odrzucona ("+r.status+"). Sprawdź dane i uprawnienia.")
   return r.json()
 }
 useEffect(()=>{
   if(!token)return
   const ws=new WebSocket(location.origin.replace(/^http/,"ws")+"/events",["sg",token])
   let timeout:number
   ws.onmessage=()=>{clearTimeout(timeout);timeout=window.setTimeout(reload,500)}
   const timer=setInterval(reload,30000)
   return ()=>{clearTimeout(timeout);ws.close();clearInterval(timer)}
 },[token])
 useEffect(()=>{
   if(!token)return
   let active=true
   load(true)
   const op=thread?"sessions_history":page
   const current=op==="context_get"&&!query?Promise.resolve([]):api(op,{query,offset,name:thread?.name})
   const more=(key:string)=>key===op?current:api(key)
   Promise.all([current,more("agents_list"),more("secrets_list"),more("approvals_list"),page==="overview"?more("sessions_grouped"):Promise.resolve([])]).then(([r,d,s,a,t])=>{
     if(active){set(r);agents(d);secrets(s);approvals(a);threadsSet(t)}
   }).catch(e=>{if(active)err(e.message)}).finally(()=>{if(active)load(false)})
   return ()=>{active=false}
 },[page,project,query,tick,token,offset,thread])
 async function send(operation:string,args:any){
   if(busy)return
   err("");note("");lock(true)
   try{
     if(operation==="policies_set"&&args.mode==="use_only"){
       if(!confirm("Zezwolić na użycie tego tokenu w api.github.com/user do sprawdzania loginu GitHub?"))return
       args.allowed_operation="github_identity"
     }
     if(operation==="policies_set"&&args.mode==="allow"&&!confirm("Zezwolić na stałe ujawnianie sekretu temu klientowi bez kolejnych pytań?"))return
     const result=await api(operation,args)
     if(result.code)pair(result.code)
     else note("Zapisano zmiany.")
     add(false);show(null);reload()
   }catch(e){err(String(e))}finally{lock(false)}
 }
 const brand=<div className="brand"><Orbit/>StarGuide</div>
 if(!token)return <div className="login">{brand}<article><h1>Panel administratora</h1><p>{location.host}</p><form onSubmit={e=>{e.preventDefault();err("");login(String(new FormData(e.currentTarget).get("token")).trim())}}><label>Klucz właściciela<input type="password" name="token" autoComplete="off" required/></label><button>Otwórz panel <ArrowRight/></button></form><output>{error}</output></article></div>
 function editor(){
   return <form className="editor" onSubmit={e=>{
    e.preventDefault()
    const a:any=Object.fromEntries(new FormData(e.currentTarget))
    if(kind==="memory")send(op,{name:a.name,body:{text:a.text}})
    else if(entry){
      const {name,version,extra,...body}=a
      try{send(op,{name,version,body:{...JSON.parse(extra||"{}"),...body}})}catch{err("Sprawdź dodatkowe pola JSON.")}
    }else send(op,a)
   }}>
    {fields.map(k=><label key={k}>{labels[k]}
    {k==="mode"?<select name={k}>{["ask","deny","allow","use_only"].map(v=><option key={v} value={v}>{label(v)}</option>)}</select>:
    k==="device"||k==="recipient"?<select required name={k}><option value="">Wybierz urządzenie</option>{devices.map(d=><option key={d.id} value={d.id}>{d.name} · {d.client} / {d.bot}</option>)}{k==="recipient"&&Array.from(new Set(devices.map(d=>d.client))).map(c=><option key={c} value={c}>Dowolny klient · {c}</option>)}</select>:
    k==="text"||k==="instructions"?<textarea name={k} required rows={5}/>:
    <input name={k} required={k!=="description"} list={k==="name"&&["secrets","policies"].includes(kind)?"keys":undefined} type={k==="value"?"password":"text"} autoComplete="off" placeholder={k==="version"?"1.0.0":k==="client"?"codex, grok, claude…":k==="name"&&fields.includes("version")?"małe-litery-i-cyfry":""}/>}</label>)}
    <datalist id="keys">{vault.map(v=><option key={v.name} value={v.name}/>)}</datalist>
    {fields.includes("version")&&<details><summary>Dodatkowe pola (JSON)</summary><textarea name="extra"/></details>}
    {kind==="policies"&&<p>Stała zgoda ujawnia wartość klientowi i może przekazać ją dostawcy modelu.</p>}
    <button disabled={busy}>{action}</button></form>
 }
 const list=(items:any[],render:(r:any)=>React.ReactNode)=><div className="list">{items.map(r=><React.Fragment key={r.id||r.name}>{render(r)}</React.Fragment>)}</div>
 const agent=(r:any)=><div className="line"><Monitor/><div><strong>{r.name}</strong><small>{r.client} · {r.bot} · {date(r.seen)}</small></div><span className={r.active?"good":"badge"}>{r.active?"Aktywny":"Nieaktywny"}</span>{kind==="agents"&&<button className="danger" onClick={()=>confirm("Odłączyć "+r.name+"?")&&send("devices_revoke",{id:r.id})}>Odłącz</button>}</div>
 const conversation=(r:any)=><button className="line link" onClick={()=>go("sessions_grouped",r)}><MessagesSquare/><div><strong>{title(r)}</strong><small>{date(r.created)} · {r.total} wpisów</small></div><ArrowRight/></button>
 const metrics:any[]=[["agents_list",devices.length,devices.filter(d=>d.active).length+" aktywnych"],["sessions_grouped",threads.length,threads.reduce((a,t)=>a+t.total,0)+" wpisów"],["secrets_list",vault.length,"Zapisane sekrety"],["approvals_list",requests.length,"Czeka na decyzję"]]
 const remove=(id:string)=><button className="danger" aria-label="Usuń wpis" onClick={()=>confirm("Usunąć ten wpis i jego indeks?")&&send("entry_delete",{id})}><Trash2/></button>
 function record(r:any){
   if(kind==="agents")return agent(r)
   if(kind==="sessions"){
    if(!thread)return conversation(r)
    const raw=parse(r.body.text),msg=raw.payload||raw.message||raw
    const role=msg.role||raw.type,tool=!["user","assistant"].includes(role)
    const text=readable(msg)
    const body=<><div className="prose">{text||"Załącznik"}</div><div className="row"><small>Wpis {r.body.number} · {date(raw.timestamp||r.created)}</small>{remove(r.id)}</div></>
    return <article className={role==="user"?"user":""}>{tool?<details><summary>{msg.name||label(msg.type)||"Narzędzie"}</summary>{body}</details>:<><strong>{role==="user"?"Ty":"Asystent"}</strong>{body}</>}</article>
   }
   if(kind==="context"){
     const v=r.content.startsWith(r.name+" ")?r.content.slice(r.name.length+1):r.content
     return <article><small>{label(r.kind)} · {date(r.created)}</small><strong>{r.kind==="sessions"?"Fragment rozmowy":r.name}</strong><div className="prose">{typeof parse(v)==="string"&&r.kind==="sessions"?"Otwórz wpis, aby przeczytać pełną treść.":readable(v)}</div><button className="soft" onClick={()=>inspect(r,r.kind)}>Otwórz wpis</button>{detail?.id===r.id&&<div className="prose">{readable(detail.body)}</div>}</article>
   }
   if(entry)return <article><div className="row"><div><strong>{r.name}</strong><small>{kind!=="memory"&&"v"+r.version+" · "}{date(r.created)} · {who(r.author)}</small></div><span className={r.published?"good":"badge"}>{r.published?"Opublikowano":"Do weryfikacji"}</span></div>
   {detail?.id===r.id&&<div className="prose">{readable(detail.body)}</div>}
   <div className="row"><button className="soft" onClick={()=>inspect(r,kind)}>{detail?.id===r.id?"Zwiń":"Pokaż treść"}</button>{!r.published&&detail?.id===r.id&&<button onClick={()=>send("entry_approve",{id:r.id})}>Zatwierdź wersję</button>}{remove(r.id)}</div></article>
   if(kind==="secrets")return <div className="line"><KeyRound/><div><strong>{r.name}</strong><small>Wersja {r.version}</small></div><span className="good">Zaszyfrowano</span></div>
   if(kind==="policies")return <div className="line"><ShieldCheck/><div><strong>{r.name}</strong><small>{who(r.device)} · {r.until_at?date(r.until_at):"Bez terminu"}</small></div><span className="badge">{label(r.mode)}</span></div>
   if(kind==="audit")return <div className="line"><History/><div><strong>{label(r.action)}</strong><small>{who(r.actor)} {r.target&&" · "+r.target}</small></div><small>{date(r.created)}</small></div>
   if(kind==="approvals")return <article><strong>{r.name} · v{r.version}</strong><small>{r.device_name} · {r.client} / {r.bot} · wygasa {date(r.expires)}</small><p>{r.purpose}</p><div className="row">{[true,false].map(allow=><button key={String(allow)} className={allow?"":"danger"} onClick={()=>send("approvals_decide",{id:r.id,allow})}>{allow?"Zezwól raz":"Odmów"}</button>)}</div></article>
   return <article><div className="row"><strong>{who(r.sender)} → {who(r.recipient)}</strong><span className="badge">{label(r.status)}</span></div><small>{date(r.created)}</small><div className="prose">{r.body}</div>{r.result&&<p>Wynik · {r.result}</p>}
   {kind==="tasks"&&["pending","running","waiting_for_user"].includes(r.status)&&<div className="row"><button className="danger" onClick={()=>send("tasks_resolve",{id:r.id})}>Anuluj</button><button onClick={()=>confirm("Ponowić zadanie?")&&send("tasks_resolve",{id:r.id,status:"pending"})}>Ponów</button></div>}</article>
 }
 async function inspect(r:any,k:string){
   if(detail?.id===r.id)return show(null)
   try{const [item]=await api(k+(k==="sessions"?"_read":"_get"),{id:r.id});show(item)}catch(e){err(String(e))}
 }
 const filtered=kind==="sessions"&&!thread?rows.filter(r=>(title(r)+r.name).toLowerCase().includes(query.toLowerCase())):rows
 const limit=thread?50:200
 const pager=(entry||thread)&&(offset>0||rows.length===limit)&&<div className="row"><button disabled={!offset} onClick={()=>skip(offset-limit)}>Wstecz</button><small>Strona {offset/limit+1}</small><button disabled={rows.length<limit} onClick={()=>skip(offset+limit)}>Dalej</button></div>

 return <main>
 {menu&&<button aria-label="Zamknij menu" className="shade" onClick={()=>toggle(false)}/>}
 <aside className={menu?"open":""}>{brand}
 {Object.entries(nav).map(([id,[name,Icon]],i)=><React.Fragment key={id}>{[0,4,9].includes(i)&&<h4>{i===0?"Projekt":i===4?"Praca":"Bezpieczeństwo"}</h4>}<button className={page===id?"active":""} onClick={()=>go(id)}><Icon/>{name}{id==="approvals_list"&&requests.length>0&&<b>{requests.length}</b>}</button></React.Fragment>)}
 <div className="server"><small>Serwer</small>{location.host}</div></aside>
 <section><header><button className="mobile soft" aria-label="Menu" onClick={()=>toggle(true)}><Menu/></button>
 <form key={project} onSubmit={e=>{e.preventDefault();const p=String(new FormData(e.currentTarget).get("p")).trim();if(p){setProject(p);go("overview")}}}><input aria-label="Projekt" name="p" required defaultValue={project}/><button className="soft">Zmień projekt</button></form>
 <button className="soft" aria-label="Odśwież" onClick={reload}><RefreshCw/></button><button className="soft" aria-label="Wyloguj" onClick={()=>location.reload()}><LogOut/><span>Wyloguj</span></button></header>
 <div className="wrap" key={page+project+(thread?.name||"")}>
 {thread&&<button className="soft" onClick={()=>go(page)}><ChevronLeft/>Rozmowy</button>}
 <div className="row"><h1>{thread?title(thread):nav[page as keyof typeof nav][0]}</h1>{action&&<button onClick={()=>{add(!adding);pair("");note("")}}>{adding?<><X/>Zamknij</>:<><Plus/>{action}</>}</button>}</div>
 <output role="alert">{error}</output>{notice&&<p role="status">{notice}</p>}
 {page==="overview"?<>
 <p>Projekt <strong>{project}</strong> · aktywność urządzeń z ostatnich 2 minut</p>
 <div className="metrics">{metrics.map(([id,n,caption])=>{const [name,Icon]=nav[id as keyof typeof nav];return <button key={id} onClick={()=>go(id)}><Icon/>{name}<b>{n}</b><small>{caption}</small></button>})}</div>
 <div className="columns"><article><h2>Ostatnie rozmowy</h2>{list(threads.slice(0,4),conversation)}{!threads.length&&<p>Nie zaimportowano jeszcze rozmów.</p>}<button className="soft" onClick={()=>go("sessions_grouped")}>Wszystkie rozmowy <ArrowRight/></button></article>
 <article><h2>Urządzenia</h2>{list(devices.slice(0,5),agent)}{!devices.length&&<p>Sparuj pierwsze urządzenie kodem jednorazowym.</p>}<button className="soft" onClick={()=>go("agents_list")}>Zarządzaj urządzeniami <ArrowRight/></button></article></div>
 <article><h2>Biblioteka projektu</h2>{["memory","skills","bots"].map((k,i)=>{const item=rows.find(r=>r.kind===k);return <button key={k} className="line link" onClick={()=>go(["memory_list","skills_search","bots_list"][i])}><div>{label(k)}</div>{item?.pending>0&&<small>Do zatwierdzenia · {item.pending}</small>}<b>{item?.total||0}</b><ArrowRight/></button>})}</article>
 </>:<>
 {kind==="policies"&&<p>Domyślnie każdy odczyt wymaga zgody. Nowa reguła dla tej samej pary zastąpi poprzednią.</p>}
 {kind==="secrets"&&<p>Wartości są ukryte. Zapis pod istniejącą nazwą tworzy nową wersję.</p>}
 {adding&&editor()}
 {code&&<article>Kod jednorazowy na 10 minut <p className="code">{code}</p><div className="row"><button onClick={async()=>{try{await navigator.clipboard.writeText(code);note("Skopiowano kod.")}catch{err("Skopiuj kod ręcznie.")}}}><Copy/>Kopiuj</button><button className="soft" onClick={()=>pair("")}>Ukryj</button></div></article>}
 {(entry||kind==="context"||kind==="sessions"&&!thread)&&<form onSubmit={e=>{e.preventDefault();search(String(new FormData(e.currentTarget).get("q")).trim());skip(0);show(null);reload()}}><input name="q" type="search" aria-label="Szukaj" placeholder={kind==="context"?"Szukaj w treści projektu":"Filtruj po nazwie"} onChange={e=>{if(!e.target.value){search("");skip(0)}}}/><button><Search/>Szukaj</button></form>}
 {pager}
 {["agents","secrets","policies","audit"].includes(kind)||kind==="sessions"&&!thread?<article>{list(filtered,record)}</article>:filtered.map((r,i)=><React.Fragment key={r.id+i}>{record(r)}</React.Fragment>)}
 {!filtered.length&&!error&&<div className="empty">{loading?"Wczytywanie…":kind==="context"&&!query?"Wpisz szukaną frazę.":kind==="approvals"?"Nie masz oczekujących próśb o dostęp.":query?"Nie znaleziono wyników.":"Brak wpisów w tym widoku."}</div>}
 {pager&&<div onClick={()=>window.scrollTo(0,0)}>{pager}</div>}
 </>}
 </div></section></main>
}
createRoot(document.getElementById("root")!).render(<App/>)
