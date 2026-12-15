import {itemPolicy} from './item-policy';
import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import './style.css';
import './dashboard.css';
import {Trips} from './Trips';

type User = { id: string; name: string; email: string; createdAt: string; lastLoginAt: string };
function initials(name: string) {
  const words = name.trim().split(/\s+/).filter(Boolean);
  if (!words.length) return '●';
  const ends = words.length === 1 ? words : [words[0], words[words.length - 1]];
  return ends.map(word => Array.from(word)[0]).join('').toUpperCase();
}
function App() {
  const [user, setUser] = useState<User | null>(null);
  const [token, setToken] = useState('');
  const [configured, setConfigured] = useState(false);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [profile, setProfile] = useState(false);
  const [privacy, setPrivacy] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [error, setError] = useState(new URLSearchParams(location.search).has('authError') ? 'Google sign-in did not complete. Please try again.' : '');
  const [notice, setNotice] = useState('');
  async function load() {
    const status = await fetch('/api/v1/status');
    if (!status.ok) throw new Error('API unavailable. Check that the .NET server is running.');
    setConfigured((await status.json()).googleConfigured);
    const me = await fetch('/api/v1/me');
    if (me.ok) setUser(await me.json());
    else if (me.status === 401) setUser(null);
    else throw new Error('Could not load your account. Check SQL Server and retry.');
    const csrf = await fetch('/api/v1/auth/csrf');
    if (!csrf.ok) throw new Error('Could not start a secure session. Reload to retry.');
    setToken((await csrf.json()).token);
  }
  useEffect(() => { load().catch(e => setError(e.message)).finally(() => setLoading(false)); }, []);
  async function mutate(path: string, method: string) {
    setBusy(true); setError(''); setNotice('');
    try {
      const response = await fetch(path, { method, headers: { 'X-CSRF-TOKEN': token } });
      if (!response.ok) throw new Error('Request failed. Reload the page and try again.');
      setConfirmDelete(false);
      setProfile(false); setPrivacy(false);
      await load();
      setNotice(method === 'DELETE' ? 'Your account was deleted from this local database.' : 'You have signed out of CarryBridge.');
    } catch (e) { setError(e instanceof Error ? e.message : 'Request failed.'); }
    finally { setBusy(false); }
  }
  return <div className="shell">
    <header>
      <a className="brand" href="/" aria-label="CarryBridge home">
        <span className="brandmark" aria-hidden="true">
          <svg width="26" height="26" viewBox="0 0 32 32" fill="currentColor">
            <path transform="rotate(38 16 16)" d="M16 2c1.25 0 2 2.1 2 4v5.2l10.5 7v2.5l-10.6-4.1-.45 7.35 3.8 3.2v1.7L16 27.2l-5.25 1.65v-1.7l3.8-3.2-.45-7.35-10.6 4.1v-2.5l10.5-7V6c0-1.9.75-4 2-4Z"/>
          </svg>
        </span>CarryBridge
      </a>
      {user && <button type="button" title="Your profile" aria-label="Your profile" aria-expanded={profile}
        style={{width:44,height:44,padding:0,borderRadius:"50%",border:"1px solid #315448",background:"#214438",color:"white",fontWeight:700,cursor:"pointer"}}
        onClick={() => setProfile(true)}>{initials(user.name)}</button>}
    </header>
    <main style={user ? {display:"block"} : undefined}>{user ? !profile && <section className="intro dash" aria-label="Dashboard">
      <span className="eyebrow">MEMBER DASHBOARD</span>
      <h1>Find a trip or list yours.</h1>
      <p className="lede">Search upcoming journeys or offer spare space on your next flight.</p>
      <Trips token={token} name={user.name}/>
      <h2>Plan your first handover</h2><p className="muted">Choose a checklist before publishing or searching for a trip.</p>
      <details><summary>Which items can I send, and who is responsible if there is a dispute?</summary>{itemPolicy.map(p=><p key={p}>{p}</p>)}</details>
      <details><summary><span aria-hidden="true">▣</span> I want to send an item</summary><p>Note the pickup and destination cities, your delivery window, and the item’s contents, size and value. Keep private addresses out of public descriptions.</p></details>
      <details><summary><span aria-hidden="true">✈</span> I’m travelling and can carry an item</summary><p>Note your route, travel dates and available luggage space. Before accepting an item, check its contents and the rules for your airline and destination.</p></details>
    </section> : <section className="intro"><span className="eyebrow">A LITTLE SPACE. A BIG CONNECTION.</span><h1>Good things<br/>travel together.</h1><p className="lede">A community for connecting people who need something delivered with people already making the journey.</p>
    <div className="route" aria-label="Illustration of a connection between two journeys"><div><span className="dot"/>Your journey</div><span className="route-line">✈</span><div><span className="dot end"/>Their connection</div></div>
    <div className="principles"><div><b>01</b><span>Connect with people</span></div><div><b>02</b><span>Make room for possibility</span></div><div><b>03</b><span>Build trust, together</span></div></div>
    <p className="scope-note">Sign in to find upcoming trips or share your spare luggage space.</p></section>}
    {(!user || profile) && <section className="panel" aria-labelledby="panel-title">
    {user && profile && <button type="button" aria-label="Back to trips"
      style={{display:'grid',placeItems:'center',width:44,height:44,padding:0,marginBottom:16,border:0,borderRadius:'50%',background:'#e8f1ea',color:'#174a3d',cursor:'pointer'}}
      onClick={() => {setProfile(false); setPrivacy(false); setConfirmDelete(false);}}>
      <svg aria-hidden="true" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="3.4" strokeLinecap="round" strokeLinejoin="round"><path d="M20 12H4m7-7-7 7 7 7"/></svg>
    </button>}
    {loading ? <p role="status">Starting your secure session…</p> : user ? <><span className="eyebrow">YOUR ACCOUNT</span><h2 id="panel-title">Your profile</h2><dl><dt>Name</dt><dd>{user.name || 'Not supplied by Google'}</dd><dt>Email</dt><dd>{user.email}</dd></dl><h2>Account activity</h2>
      <dl className="activity"><div><dt>Latest Google sign-in</dt><dd><time dateTime={user.lastLoginAt}>{new Date(user.lastLoginAt).toLocaleString(undefined,{dateStyle:'medium',timeStyle:'short'})}</time></dd></div>
      <div><dt>Member since</dt><dd><time dateTime={user.createdAt}>{new Date(user.createdAt).toLocaleDateString(undefined,{dateStyle:'medium'})}</time></dd></div></dl><div className="action-row"><button className="neutral" disabled={busy} onClick={() => mutate('/api/v1/auth/logout', 'POST')}><span aria-hidden="true">⇥</span> Sign out</button><button type="button" className="negative" disabled={busy} aria-expanded={confirmDelete} onClick={() => setConfirmDelete(!confirmDelete)}><span aria-hidden="true">×</span> Delete my account</button></div>{confirmDelete && <div role="group" aria-label="Confirm account deletion"><p>This permanently removes your account from the local database and signs you out. Signing in again creates a new account. It does not delete your Google account or backups.</p><div className="action-row"><button className="negative" disabled={busy} onClick={() => mutate('/api/v1/me', 'DELETE')}><span aria-hidden="true">×</span> Yes, delete my account</button><button className="neutral" disabled={busy} onClick={() => setConfirmDelete(false)}><span aria-hidden="true">↶</span> Cancel</button></div></div>}</> : <><span className="eyebrow">WELCOME TO CARRYBRIDGE</span><h2 id="panel-title">Start with a hello.</h2><p className="muted">Create your account or pick up where you left off.</p><form method="post" action="/api/v1/auth/google"><input type="hidden" name="__RequestVerificationToken" value={token}/><button className="button google" disabled={!configured || !token || busy}><span className="google-g" aria-hidden="true">G</span>Continue with Google</button></form>{!configured && <p className="setup">Google sign-in is not configured yet. Follow the Google Cloud setup in README.md, then restart the API.</p>}<div className="privacy-note"><span aria-hidden="true">◇</span><div><strong>Only the essentials.</strong><p>We store your name, email, a Google account identifier and account timestamps. We never request access to your Gmail inbox.</p></div></div><p className="muted small">Continuing creates or updates your local account. Read the development privacy information below before signing in.</p></>}
    {error && <p className="error" role="alert">{error}</p>}{notice && <p role="status">{notice}</p>}<button className="text-button" aria-expanded={privacy} onClick={() => setPrivacy(!privacy)}><span aria-hidden="true">◇</span> Privacy & your data {privacy ? '−' : '+'}</button>
    {privacy && <div className="privacy-details"><h3>Local development notice</h3><p>This is a developer-operated prototype, not a public service. Do not invite real customers yet.</p><p>Google processes sign-in under its own policies. CarryBridge stores your account details and any trips you publish in local SQL Server. Signed-in members can see your name and published trip details, not your email. Removing a listing or deleting your account removes its trips from the active database. No analytics or marketing cookies are installed; secure cookies maintain sign-in and prevent forged requests.</p><p>You can delete your account from your profile. Local records remain until deletion; backups, if you create them, require separate deletion/expiry. The developer must define the controller, lawful basis, contact details, retention and processor agreements before launch.</p><p>Security controls support privacy but do not certify GDPR compliance.</p></div>}
    </section>}</main><footer><span>CarryBridge · Account starter</span><span>No inbox access. No advertising trackers.</span></footer>
  </div>;
}
createRoot(document.getElementById('root')!).render(<App/>);
