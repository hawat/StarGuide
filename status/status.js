const get = s => document.querySelector(s)
get('#host').textContent = location.hostname
const date = value => new Date(value).toLocaleString('pl-PL')
function cell(parent, tag, text) {
  const node = document.createElement(tag)
  node.textContent = text
  parent.append(node)
  return node
}
async function refresh() {
  if (get('button').disabled) return
  get('button').disabled = true
  const heading = get('h1')
  try {
    const res = await fetch('/status/data', {cache:'no-store', signal:AbortSignal.timeout(7000)})
    if (!res.ok) throw Error()
    const {clients, counts:c, uptime, connections, tracing, model} = await res.json()
    const metrics = get('#metrics')
    metrics.replaceChildren()
    const values = {
      'Model BGE-M3': model?'Dostępny':'Niedostępny',
      'Aktywni / sparowani': clients.filter(d=>d.active).length+' / '+clients.length,
      'Połączenia WebSocket': connections,
      'Wpisy': c.entries,
      'Wektory / fragmenty': c.indexed+' / '+c.chunks,
      'W kolejce': c.pending,
      'W toku': c.running,
      'Do indeksacji': c.chunks-c.indexed,
      'Czas pracy API': Math.floor(uptime/3600)+' h '+Math.floor(uptime%3600/60)+' min'
    }
    for (const [label,value] of Object.entries(values)) cell(cell(metrics,'div',label),'b',value)
    const body = get('tbody')
    body.replaceChildren()
    for (const d of clients) {
      const row = cell(body,'tr','')
      cell(row,'td',d.client)
      cell(row,'td',d.ref)
      cell(row,'td',d.active?'● Aktywny':'Nieaktywny').className = d.active?'ok':''
      cell(row,'td',d.seen?date(d.seen):'Brak kontaktu')
    }
    get('#empty').textContent = clients.length?'':'Brak sparowanych klientów na tym serwerze.'
    get('#otel').textContent = 'Eksport śladów OTLP '+(tracing?'włączony':'wyłączony')
    heading.className = 'ok'
    heading.textContent = '● API i baza danych działają'
    get('#time').textContent = 'Ostatni odczyt · '+date(Date.now())
  } catch {
    heading.className = ''
    heading.textContent = 'Brak odpowiedzi · dane nieaktualne'
  } finally { get('button').disabled = false }
}
get('button').onclick = refresh
refresh()
setInterval(refresh,15000)
