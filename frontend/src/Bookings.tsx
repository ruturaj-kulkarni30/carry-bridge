import {acknowledgeItems} from './item-policy';
import './booking-form.css';
import './request-actions.css';
import './request-card.css';
import {useEffect,useState} from 'react';
type Order={id:string;kg:number;items:string|null;status:string;reason:string|null;travelDate:string;originCity:string;destinationCity:string;owner:boolean;other:string};
type Message={id:number;body:string;sentAt:string;mine:boolean};
async function post(path:string,token:string,body:unknown){
  const r=await fetch('/api/v1/bookings/'+path,{method:'POST',headers:{'Content-Type':'application/json','X-CSRF-TOKEN':token},body:JSON.stringify(body)});
  if(!r.ok) throw Error((await r.json().catch(()=>({}))).error||'Request failed. Refresh and try again.');
}
function useFeed<T>(url:string,version:number){
  const [rows,set]=useState<T[]>([]),[error,err]=useState(''),[loading,load]=useState(true);
  useEffect(()=>{const a=new AbortController();let timer:number;
    async function read(){try{const r=await fetch(url,{signal:a.signal});if(!r.ok)throw Error();const data=await r.json();if(!a.signal.aborted){set(data);err('')}}
      catch{if(!a.signal.aborted)err('Could not refresh. Check your connection or sign in again.')}
      finally{if(!a.signal.aborted){load(false);timer=window.setTimeout(read,5000)}}}
    void read();return()=>{a.abort();clearTimeout(timer)}},[url,version]);
  return {rows,error,loading};
}
export function RequestTrip({id,kg,token,onSent}:{id:string;kg:number;token:string;onSent:()=>void}){
  const [busy,B]=useState(false),[note,N]=useState('');
  return <details><summary>Request space on this trip</summary><form className="parcel-form" onSubmit={async e=>{
    e.preventDefault();const form=e.currentTarget;const field=form.elements.namedItem('items') as HTMLTextAreaElement;if(!field.value.trim()){field.setCustomValidity('List at least one item.');field.reportValidity();return}if(!acknowledgeItems('Send this booking request?'))return;B(true);N('');
    try{await post('trip/'+id,token,{kg:Number(new FormData(form).get('kg')),items:new FormData(form).get('items')});N('Request sent. Open My Requests to discuss the items.');form.reset();field.style.height="";onSent()}
    catch(e){N((e as Error).message)}finally{B(false)}
  }}><div className="parcel-intro"><h4>Your booking request</h4><small>The traveller will review your items before confirming.</small></div><label>Weight to book <span className="weight-field"><input aria-label="Weight to book in kilograms" placeholder="0.00" name="kg" type="number" required min=".01" max={kg} step=".01"/><b aria-hidden="true">kg</b></span><small>Up to {kg.toLocaleString()} kg</small></label>
  <div className="parcel-editor"><label htmlFor={id+"-items"}>Items to send</label><small id={id+"-hint"}>List one item per line, including its quantity.</small><div className="editor-box"><span><button type="button" className="neutral" onClick={e=>{const t=e.currentTarget.form?.elements.namedItem("items") as HTMLTextAreaElement;if(!t)return;const start=t.selectionStart,end=t.selectionEnd;const line=t.value.lastIndexOf("\n",Math.max(0,start-1))+1;const list=t.value.slice(line,end).replace(/^/gm,"• ");if(t.value.length+list.length-(end-line)>1000)return;t.setRangeText(list,line,end,"end");t.dispatchEvent(new Event("input",{bubbles:true}));t.focus()}}>• Add bullets</button></span><textarea id={id+"-items"} aria-describedby={id+"-hint"} onInput={e=>{const t=e.currentTarget;t.setCustomValidity("");t.style.height="auto";t.style.height=(t.scrollHeight+2)+"px"}} name="items" required maxLength={1000} placeholder={'2 paperback books\n1 wool scarf'}/></div></div><button disabled={busy||!token}><span aria-hidden="true">➤</span> Send Booking Request</button></form><p role="status">{note}</p></details>
}
function Chat({id,token,name,other}:{id:string;token:string;name:string;other:string}){
  const [v,V]=useState(0),[busy,B]=useState(false),[err,E]=useState('');
  const feed=useFeed<Message>('/api/v1/bookings/'+id+'/messages',v);
  return <section className="conversation" aria-label="Private booking chat"><h4>Private chat</h4><div className="conversation-log">
    {feed.loading?'Loading…':!feed.rows.length&&!feed.error?<p className="chat-empty">No messages yet. Ask about the items or agree on a handover point.</p>:null}
    {feed.rows.map(m=><p className={m.mine?"bubble mine":"bubble"} key={m.id}><strong><bdi>{m.mine?name:other}</bdi></strong> · {new Date(m.sentAt).toLocaleString()}<br/>{m.body}</p>)}</div>
    <form onSubmit={async e=>{e.preventDefault();const f=e.currentTarget;B(true);E('');
      try{await post(id+'/messages',token,{body:new FormData(f).get('body')});f.reset();V(v=>v+1)}catch(e){E((e as Error).message)}finally{B(false)}}}>
      <input aria-label="Message" placeholder="Write a message…" name="body" required maxLength={2000}/><button disabled={busy||!token}><span aria-hidden="true">➤</span> Send</button></form>
    {(err||feed.error)&&<p role="alert">{err||feed.error}</p>}</section>
}
function Card({o,token,refresh,name}:{name:string;o:Order;token:string;refresh:()=>void}){
  const [busy,B]=useState(false),[reason,R]=useState(''),[reject,J]=useState(false),[chat,C]=useState(false),[err,E]=useState('');
  async function decide(accept:boolean,final=false){if(accept&&!acknowledgeItems(final?"Confirm that you will carry these items?":"Approve these items?"))return;B(true);E('');try{await post(o.id+'/decision',token,{accept,reason,final});refresh()}catch(e){E((e as Error).message)}finally{B(false)}}
  return <article className="review-card"><div className="review-top"><strong data-status={o.status}>{o.status==='Accepted'?'Awaiting final confirmation':o.status==='Pending'?'Pending review':o.status}</strong></div>
    <h4 className="review-route"><bdi>{o.originCity}</bdi> <span>→</span> <bdi>{o.destinationCity}</bdi></h4>
    <dl className="review-facts"><div><dt>{o.owner?'Sender':'Traveller'}</dt><dd><bdi>{o.other}</bdi></dd></div><div><dt>Travel date</dt><dd><time dateTime={o.travelDate}>{new Intl.DateTimeFormat(undefined,{dateStyle:'full',timeZone:'UTC'}).format(new Date(o.travelDate.slice(0,10)+'T00:00:00Z'))}</time></dd></div><div><dt>Requested weight</dt><dd>{o.kg.toLocaleString()} kg</dd></div></dl>
    <div className="review-items"><strong>Items to carry</strong><p dir="auto">{o.items||'Not recorded on this older request'}</p></div>{o.status==='Unknown'&&<p>Travel date passed. Handover not verified.</p>}
    {o.status==='Rejected'&&<p>Reason: {o.reason}</p>}
    {['Pending','Accepted','Confirmed'].includes(o.status)&&<div className="request-actions" role="group" aria-label="Request actions">
      {o.owner&&o.status!=='Confirmed'&&<>
        <button className="approve" disabled={busy||!token} onClick={()=>decide(true,o.status==='Accepted')}><span aria-hidden="true">✓</span>{o.status==='Accepted'?'Confirm booking':'Approve items'}</button>
        <button className="reject" disabled={busy} aria-expanded={reject} onClick={()=>J(!reject)}><span aria-hidden="true">✕</span>Reject</button>
      </>}
      <button className="chat" aria-expanded={chat} onClick={()=>C(!chat)}><svg aria-hidden="true" width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M5 3h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9l-6 4V5a2 2 0 0 1 2-2Z"/><path d="M7 8h10M7 12h7"/></svg>{chat?'Close chat':'Open chat'}</button>
    </div>}
    {reject&&o.owner&&['Pending','Accepted'].includes(o.status)&&<form onSubmit={e=>{e.preventDefault();void decide(false)}}><label>Reason for rejection <input value={reason} required maxLength={500} onChange={e=>R(e.target.value)}/></label>
    <button className="negative" disabled={busy||!reason.trim()||!token}><span aria-hidden="true">×</span> Send rejection</button></form>}
    {chat&&['Pending','Accepted','Confirmed'].includes(o.status)&&<Chat name={name} other={o.other} id={o.id} token={token}/>}
    {err&&<p role="alert">{err}</p>}</article>
}
export function Bookings({token,confirmed,name}:{name:string;token:string;confirmed:boolean}){
  const [v,V]=useState(0);const feed=useFeed<Order>('/api/v1/bookings',v);
  const today=new Date().toISOString().slice(0,10); // Match the API's UTC travel-date cutoff.
  const rows=feed.rows.filter(o=>(o.status==='Confirmed')===confirmed).sort((a,b)=>{
    const x=a.travelDate.slice(0,10),y=b.travelDate.slice(0,10);
    if((x<today)!==(y<today))return x<today?1:-1;
    return (x<today?y.localeCompare(x):x.localeCompare(y)) || a.id.localeCompare(b.id);
  });
  const [received,setReceived]=useState(false);
  return <section><h2>{confirmed?'My Bookings':'My Requests'}</h2>
    {!confirmed&&<div className="request-tabs" role="tablist" aria-label="Request direction">{[false,true].map(owner=><button type="button" key={String(owner)} role="tab" id={'request-tab-'+owner} aria-controls="requests-panel" aria-selected={received===owner} tabIndex={received===owner?0:-1} onClick={()=>setReceived(owner)} onKeyDown={e=>{
      if(!['ArrowLeft','ArrowRight','Home','End'].includes(e.key))return;
      e.preventDefault();const next=e.key==='Home'?false:e.key==='End'?true:!owner;
      setReceived(next);document.getElementById('request-tab-'+next)?.focus();
    }}>{owner?'Requests Received':'Requests Sent'}</button>)}</div>}
    <div id={confirmed?undefined:'requests-panel'} role={confirmed?undefined:'tabpanel'} aria-labelledby={confirmed?undefined:'request-tab-'+received} tabIndex={confirmed?undefined:0}>
    {feed.error&&<p role="alert">{feed.error}</p>}{feed.loading?'Loading…':(confirmed?[true,false]:[received]).map(owner=><section key={String(owner)}>
    <h3>{owner?'Requests received':'Requests sent'}</h3>{rows.filter(o=>o.owner===owner).map(o=><Card name={name} key={o.id} o={o} token={token} refresh={()=>V(v=>v+1)}/>)}
    {!feed.error&&!rows.some(o=>o.owner===owner)&&<p>{confirmed?'No confirmed bookings yet.':owner?'No requests received yet.':'No requests sent yet.'}</p>}</section>)}</div></section>
}
