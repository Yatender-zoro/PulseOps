import { useCallback, useEffect, useMemo, useState } from 'react'
import { api, setAccessToken, type AuthUser, type DashboardSummary, type DeadLetter, type EventStatus, type Project, type PulseEvent } from './api'

type Page = 'Overview' | 'Projects' | 'API keys' | 'Events' | 'Dead letter queue' | 'Settings'
const pages: Page[] = ['Overview', 'Projects', 'API keys', 'Events', 'Dead letter queue', 'Settings']
const icon: Record<Page, string> = { Overview: '◫', Projects: '▦', 'API keys': '⌘', Events: '◉', 'Dead letter queue': '↻', Settings: '⚙' }
const emptySummary: DashboardSummary = { totalEvents: 0, processedEvents: 0, pendingEvents: 0, failedEvents: 0, successRatePercent: 0, recentEvents: [] }

function App() {
  const [authReady, setAuthReady] = useState(false)
  const [currentUser, setCurrentUser] = useState<AuthUser | null>(null)
  const [authMode, setAuthMode] = useState<'login' | 'register'>('login')
  const [authForm, setAuthForm] = useState({ email: '', password: '' })
  const [authBusy, setAuthBusy] = useState(false)
  const [authError, setAuthError] = useState('')
  const [page, setPage] = useState<Page>('Overview')
  const [summary, setSummary] = useState(emptySummary)
  const [events, setEvents] = useState<PulseEvent[]>([])
  const [projects, setProjects] = useState<Project[]>([])
  const [deadLetters, setDeadLetters] = useState<DeadLetter[]>([])
  const [statusFilter, setStatusFilter] = useState('')
  const [projectFilter, setProjectFilter] = useState('')
  const [selectedEvent, setSelectedEvent] = useState<PulseEvent | null>(null)
  const [selectedProject, setSelectedProject] = useState<Project | null>(null)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [loading, setLoading] = useState(false)
  const [systemOnline, setSystemOnline] = useState(false)
  const [newProject, setNewProject] = useState({ name: '', description: '' })
  const [oneTimeKey, setOneTimeKey] = useState('')
  const [oneTimeKeyProjectId, setOneTimeKeyProjectId] = useState('')
  const [ingestProjectId, setIngestProjectId] = useState('')
  const [ingestKey, setIngestKey] = useState('')
  const [eventForm, setEventForm] = useState({ eventType: '', payload: '{\n  \n}' })

  useEffect(() => {
    api.post<{ accessToken: string; user: AuthUser }>('/api/auth/refresh')
      .then(({ data }) => { setAccessToken(data.accessToken); setCurrentUser(data.user) })
      .catch(() => { setAccessToken(null); setCurrentUser(null) })
      .finally(() => setAuthReady(true))
  }, [])
  const submitAuth = async (event: React.FormEvent) => {
    event.preventDefault(); setAuthBusy(true); setAuthError('')
    try {
      const { data } = await api.post<{ accessToken: string; user: AuthUser }>(`/api/auth/${authMode === 'register' ? 'register' : 'login'}`, authForm)
      setAccessToken(data.accessToken); setCurrentUser(data.user); setPage('Overview')
    } catch (error) {
      const response = (error as { response?: { data?: { message?: string } } }).response
      setAuthError(response?.data?.message ?? (authMode === 'register' ? 'Could not create the account.' : 'Email or password is incorrect.'))
    } finally { setAuthBusy(false) }
  }
  const logout = async () => {
    try { await api.post('/api/auth/logout') } finally { setAccessToken(null); setCurrentUser(null); setProjects([]); setEvents([]); setDeadLetters([]) }
  }

  const load = useCallback(async () => {
    if (!currentUser) return
    setLoading(true)
    setError('')
    try {
      const [dashboard, projectList, eventList, dlq] = await Promise.all([
        api.get<DashboardSummary>('/api/dashboard/summary'),
        api.get<Project[]>('/api/projects'),
        api.get<PulseEvent[]>('/api/events', { params: { limit: 100, status: statusFilter || undefined, projectId: projectFilter || undefined } }),
        api.get<DeadLetter[]>('/api/dead-letter', { params: { limit: 100 } }),
      ])
      setSummary(dashboard.data)
      setProjects(projectList.data)
      setEvents(eventList.data)
      setDeadLetters(dlq.data)
    } catch (e) {
      const message = e instanceof Error ? e.message : 'Could not load PulseOps data.'
      setError(message)
    } finally {
      setLoading(false)
    }
  }, [currentUser, statusFilter, projectFilter])

  useEffect(() => { void load() }, [load])

  useEffect(() => {
    if (!currentUser) return
    const timer = window.setInterval(() => { void load() }, 15000)
    return () => window.clearInterval(timer)
  }, [currentUser, load])

  useEffect(() => {
    const checkHealth = () => api.get('/api/status').then(() => setSystemOnline(true)).catch(() => setSystemOnline(false))
    void checkHealth()
    const timer = window.setInterval(() => { void checkHealth() }, 15000)
    return () => window.clearInterval(timer)
  }, [])

  const createProject = async (e: React.FormEvent) => {
    e.preventDefault()
    try {
      const response = await api.post('/api/projects', newProject)
      setOneTimeKey(response.data.apiKey)
      setOneTimeKeyProjectId(response.data.id)
      setNewProject({ name: '', description: '' })
      setNotice('Project created. Copy its ingestion key now; it is shown only once.')
      await load()
    } catch { setError('Project creation failed. Check the project details and try again.') }
  }

  const rotateKey = async (projectId: string) => {
    if (!window.confirm('Rotate this project key? The current key will stop working immediately.')) return
    try {
      const response = await api.post(`/api/projects/${projectId}/api-key/rotate`)
      setOneTimeKey(response.data.apiKey)
      setOneTimeKeyProjectId(projectId)
      setNotice('Key rotated. Copy the new key now; it is shown only once.')
    } catch { setError('Key rotation failed.') }
  }

  const revokeKey = async (projectId: string) => {
    if (!window.confirm('Revoke this project key? It will stop authenticating immediately.')) return
    try { await api.delete(`/api/projects/${projectId}/api-key`); setNotice('Project API key revoked.') }
    catch { setError('Key revocation failed.') }
  }

  const replay = async (entryId: string) => {
    try {
      const response = await api.post(`/api/dead-letter/${encodeURIComponent(entryId)}/replay`)
      setNotice(`Replay queued as stream entry ${response.data.replayStreamEntryId}.`)
      await load()
    } catch { setError('Replay failed. The entry may be invalid or Redis unavailable.') }
  }

  const ingest = async (e: React.FormEvent) => {
    e.preventDefault()
    try {
      JSON.parse(eventForm.payload)
      await api.post('/api/events', eventForm, { headers: { 'X-API-Key': ingestKey } })
      sessionStorage.setItem(`pulseops.ingestKey.${ingestProjectId}`, ingestKey)
      setNotice('Event accepted and queued for processing.')
      await load()
    } catch { setError('Ingestion failed. Check the JSON payload and project API key.') }
  }

  const processedPercent = useMemo(() => summary.totalEvents ? Math.round(summary.processedEvents / summary.totalEvents * 100) : 0, [summary])

  if (!authReady) return <div className="auth-shell"><div className="auth-card">Checking your session…</div></div>
  if (!currentUser) return <div className="auth-shell"><form className="auth-card" onSubmit={submitAuth}>
    <div className="brand"><div className="brand-mark">P</div><div><b>PulseOps</b><small>DEVELOPER WORKSPACE</small></div></div>
    <div className="auth-heading"><div className="eyebrow">{authMode === 'login' ? 'WELCOME BACK' : 'CREATE ACCOUNT'}</div><h1>{authMode === 'login' ? 'Sign in' : 'Register'}</h1><p>{authMode === 'login' ? 'Sign in to manage your projects and events.' : 'Create an account for your event projects.'}</p></div>
    {authError && <div className="alert error" role="alert">{authError}</div>}
    <label>Email<input type="email" autoComplete="email" required value={authForm.email} onChange={e => setAuthForm({ ...authForm, email: e.target.value })}/></label>
    <label>Password<input type="password" autoComplete={authMode === 'login' ? 'current-password' : 'new-password'} minLength={authMode === 'register' ? 12 : undefined} required value={authForm.password} onChange={e => setAuthForm({ ...authForm, password: e.target.value })}/>{authMode === 'register' && <small>Use at least 12 characters.</small>}</label>
    <button className="button primary auth-submit" disabled={authBusy}>{authBusy ? 'Please wait…' : authMode === 'login' ? 'Sign in' : 'Create account'}</button>
    <p className="auth-switch">{authMode === 'login' ? 'New to PulseOps?' : 'Already registered?'} <button type="button" onClick={() => { setAuthMode(authMode === 'login' ? 'register' : 'login'); setAuthError('') }}>{authMode === 'login' ? 'Create an account' : 'Sign in'}</button></p>
  </form></div>

  return <div className="shell min-h-screen">
    <aside className="sidebar">
      <div className="brand"><div className="brand-mark">P</div><div><b>PulseOps</b><small>EVENT CONTROL PLANE</small></div></div>
      <div className="workspace-label">WORKSPACE</div>
      <nav>{pages.map(item => <button key={item} className={`nav-item ${page === item ? 'active' : ''}`} onClick={() => setPage(item)}><span className="nav-icon">{icon[item]}</span>{item}{item === 'Dead letter queue' && deadLetters.length > 0 && <span className="nav-count">{deadLetters.length}</span>}</button>)}</nav>
      <div className="sidebar-bottom"><span className="status-dot"/> {systemOnline ? 'All services healthy' : 'Service health unavailable'} <small>API · REDIS · POSTGRES</small></div>
    </aside>

    <main className="main">
      <header className="topbar"><div className="breadcrumb">Workspace <span>/</span> <b>{page}</b></div><div className="top-actions"><span className="live"><i/> LIVE</span><button className="icon-button" aria-label="Refresh" onClick={() => void load()}>↻</button><span className="user-email">{currentUser.email}</span><button className="button secondary" onClick={() => void logout()}>Log out</button></div></header>
      <div className="content">
        <div className="page-heading"><div><div className="eyebrow">PULSEOPS / {page.toUpperCase()}</div><h1>{page === 'Overview' ? 'Event operations' : page}</h1><p>{page === 'Overview' ? 'Monitor the health and throughput of your event pipeline.' : pageDescription(page)}</p></div><div className="heading-actions"><span className="refresh-label">Auto refresh · 15s</span><button className="button secondary" onClick={() => void load()}>↻ <span>Refresh</span></button></div></div>

        {error && <div className="alert error"><span>!</span>{error}<button onClick={() => setError('')}>×</button></div>}
        {notice && <div className="alert success"><span>✓</span>{notice}<button onClick={() => setNotice('')}>×</button></div>}

        {page === 'Overview' && <>
          <section className="metrics">
            <Metric label="Total events" value={summary.totalEvents} change="All time" icon="◉" tone="violet" />
            <Metric label="Processed" value={summary.processedEvents} change={`${processedPercent}% of total`} icon="✓" tone="green" />
            <Metric label="Pending" value={summary.pendingEvents} change="Awaiting processing" icon="◷" tone="amber" />
            <Metric label="Failed" value={summary.failedEvents + deadLetters.length} change={`${deadLetters.length} in dead letter queue`} icon="!" tone="red" />
          </section>
          <section className="overview-grid">
            <div className="panel throughput-panel"><div className="panel-heading"><div><h2>Processing overview</h2><p>Current event delivery health</p></div><span className="period-pill">ALL TIME⌄</span></div>
              <div className="chart-area"><div className="chart-y"><span>100%</span><span>75%</span><span>50%</span><span>25%</span><span>0%</span></div><div className="chart"><div className="chart-grid"><i/><i/><i/><i/><i/></div><div className="chart-placeholder"><div className="donut" style={{ '--progress': `${summary.successRatePercent}%` } as React.CSSProperties}><div><b>{summary.successRatePercent}%</b><small>SUCCESS RATE</small></div></div><div className="chart-legend"><span><i className="legend-green"/>Processed <b>{summary.processedEvents}</b></span><span><i className="legend-amber"/>Pending <b>{summary.pendingEvents}</b></span><span><i className="legend-red"/>Failed <b>{summary.failedEvents + deadLetters.length}</b></span></div></div><div className="chart-x"><span>Events tracked</span><span>Updated live</span></div></div></div>
            </div>
            <div className="panel health-panel"><div className="panel-heading"><div><h2>System health</h2><p>API, database, and Redis connectivity</p></div><span className={systemOnline ? 'health-ok' : 'health-down'}>● {systemOnline ? 'HEALTHY' : 'UNAVAILABLE'}</span></div><div className="health-list"><Health name="API service" detail={systemOnline ? 'Accepting requests' : 'Health check failed'} healthy={systemOnline}/><Health name="PostgreSQL" detail={systemOnline ? 'Database connected' : 'Connection unavailable'} healthy={systemOnline}/><Health name="Redis" detail={systemOnline ? 'Connection available' : 'Connection unavailable'} healthy={systemOnline}/></div><div className="health-foot"><span><i/> {systemOnline ? 'Dependencies responding' : 'Check API and service logs'}</span><span>Auto checks · 15s</span></div></div>
          </section>
          <section className="panel table-panel"><div className="panel-heading"><div><h2>Recent activity</h2><p>Latest events across your projects</p></div><button className="text-button" onClick={() => setPage('Events')}>View all events →</button></div><EventTable events={summary.recentEvents} projects={projects} onSelect={setSelectedEvent}/></section>
        </>}

        {page === 'Projects' && <section className="two-column"><div className="panel"><div className="panel-heading"><div><h2>Your projects</h2><p>{projects.length} projects in this workspace</p></div></div>{projects.length ? <div className="project-list">{projects.map(p => <div className="project-row" key={p.id}><div className="project-symbol">{p.name.slice(0,1).toUpperCase()}</div><div className="project-info"><b>{p.name}</b><span>{p.description || 'No description'} · Created {date(p.createdAtUtc)}</span></div><button className="button small secondary" onClick={() => setSelectedProject(p)}>Details</button></div>)}</div> : <Empty title="No projects yet" detail="Create a project to start sending events."/>}</div><div className="panel form-panel"><h2>Create a project</h2><p>Each project gets its own isolated ingestion key.</p><form onSubmit={createProject}><label>Project name<input required value={newProject.name} onChange={e => setNewProject({ ...newProject, name: e.target.value })} placeholder="e.g. Production app"/></label><label>Description <span className="optional">OPTIONAL</span><textarea rows={4} value={newProject.description} onChange={e => setNewProject({ ...newProject, description: e.target.value })} placeholder="What will this project track?"/></label><button className="button primary">＋ Create project</button></form></div></section>}

        {page === 'API keys' && <section className="panel table-panel"><div className="panel-heading"><div><h2>Project ingestion keys</h2><p>Secrets are stored as hashes and only shown when created or rotated.</p></div></div><div className="key-notice">◈ <span>Keys are displayed once. Store them in your application secret manager after rotation.</span></div><div className="project-list">{projects.map(p => <div className="project-row" key={p.id}><div className="project-symbol">⌘</div><div className="project-info"><b>{p.name}</b><span>Credential stored as a hash · Full key hidden</span></div><span className="key-status"><i/> ACTIVE</span><button className="button small secondary" onClick={() => void rotateKey(p.id)}>Rotate key</button><button className="button small secondary" onClick={() => void revokeKey(p.id)}>Revoke</button></div>)}{!projects.length && <Empty title="No project keys" detail="Create a project to generate an ingestion key."/>}</div></section>}

        {page === 'Events' && <section className="panel table-panel"><div className="panel-heading"><div><h2>Event stream</h2><p>Browse and inspect ingested events</p></div><div className="filter-row"><select value={projectFilter} onChange={e => setProjectFilter(e.target.value)}><option value="">All projects</option>{projects.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select><select value={statusFilter} onChange={e => setStatusFilter(e.target.value)}><option value="">All statuses</option>{['Pending','Processed','Failed','Processing'].map(s => <option key={s}>{s}</option>)}</select></div></div><EventTable events={events} projects={projects} onSelect={setSelectedEvent}/></section>}

        {page === 'Dead letter queue' && <section className="panel table-panel"><div className="panel-heading"><div><h2>Dead letter queue</h2><p>Failed events retained for review and safe replay</p></div><span className="count-pill">{deadLetters.length} entries</span></div><div className="key-notice warning">! Replay enqueues the original event again. Replaying the same DLQ entry more than once returns the same queue entry.</div>{deadLetters.length ? <div className="dlq-list">{deadLetters.map(item => <div className="dlq-row" key={item.id}><div className="dlq-badge">!</div><div className="dlq-info"><b>{item.fields.EventType || 'Unknown event'}</b><span>Event {item.fields.EventId} · {item.fields.AttemptCount || '?'} attempts · {item.id}</span><small>{item.fields.FailureReason || 'No failure reason recorded'}</small></div><button className="button small secondary" onClick={() => void replay(item.id)}>↻ Replay</button></div>)}</div> : <Empty title="Dead letter queue is clear" detail="Events that exhaust retries will appear here."/>}</section>}

        {page === 'Settings' && <section className="two-column"><div className="panel form-panel"><h2>Quick event test</h2><p>Send a test event with a project ingestion key. This key is kept only in this session.</p><form onSubmit={ingest}><label>Project<select required value={ingestProjectId} onChange={e => { setIngestProjectId(e.target.value); setIngestKey(sessionStorage.getItem(`pulseops.ingestKey.${e.target.value}`) ?? '') }}><option value="">Select project</option>{projects.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}</select></label><label>Project API key<input type="password" value={ingestKey} onChange={e => setIngestKey(e.target.value)} placeholder="X-API-Key"/></label><label>Event type<input required value={eventForm.eventType} onChange={e => setEventForm({ ...eventForm, eventType: e.target.value })} placeholder="order.created"/></label><label>JSON payload<textarea rows={5} value={eventForm.payload} onChange={e => setEventForm({ ...eventForm, payload: e.target.value })}/></label><button className="button primary" disabled={!ingestProjectId}>Send event →</button></form></div></section>}
      </div>
      <footer><span>PulseOps <b>v1.0</b></span><span>Distributed event processing · <a href={`${import.meta.env.VITE_API_BASE_URL || ''}/swagger`} target="_blank" rel="noreferrer">API docs ↗</a></span></footer>
    </main>
    {loading && <div className="loading"><i/> Syncing data</div>}
    {oneTimeKey && <div className="modal-backdrop" onClick={() => setOneTimeKey('')}><div className="modal" onClick={e => e.stopPropagation()}><div className="modal-icon">⌘</div><h2>Copy your project API key</h2><p>This is the only time the full key is visible. Store it securely before closing this dialog.</p><code>{oneTimeKey}</code><button className="button primary full" onClick={() => { void navigator.clipboard?.writeText(oneTimeKey); setNotice('API key copied to clipboard.'); setOneTimeKey('') }}>Copy key and close</button><button className="button secondary full modal-use-key" onClick={() => { sessionStorage.setItem(`pulseops.ingestKey.${oneTimeKeyProjectId}`, oneTimeKey); setIngestProjectId(oneTimeKeyProjectId); setIngestKey(oneTimeKey); setPage('Settings'); setOneTimeKey(''); setNotice('Key saved for the quick event test during this browser session.') }}>Use for quick event test</button></div></div>}
    {selectedEvent && <div className="modal-backdrop" onClick={() => setSelectedEvent(null)}><div className="modal event-modal" onClick={e => e.stopPropagation()}><button className="modal-close" onClick={() => setSelectedEvent(null)}>×</button><div className="eyebrow">EVENT DETAIL</div><h2>{selectedEvent.eventType}</h2><p className="mono">{selectedEvent.id}</p><div className="detail-grid"><span>Status</span><Status status={selectedEvent.status}/><span>Project</span><b>{projects.find(p => p.id === selectedEvent.projectId)?.name ?? selectedEvent.projectId}</b><span>Received</span><b>{date(selectedEvent.receivedAtUtc)}</b><span>Processed</span><b>{selectedEvent.processedAtUtc ? date(selectedEvent.processedAtUtc) : '—'}</b></div><pre>{formatPayload(selectedEvent.payload)}</pre></div></div>}
    {selectedProject && <div className="modal-backdrop" onClick={() => setSelectedProject(null)}><div className="modal event-modal" onClick={e => e.stopPropagation()}><button className="modal-close" onClick={() => setSelectedProject(null)}>×</button><div className="eyebrow">PROJECT DETAILS</div><h2>{selectedProject.name}</h2><p>{selectedProject.description || 'No description provided.'}</p><div className="detail-grid"><span>Project ID</span><b className="mono">{selectedProject.id}</b><span>Created</span><b>{date(selectedProject.createdAtUtc)}</b><span>Ingestion key</span><b>Stored as a hash</b></div><button className="button secondary" onClick={() => { setSelectedProject(null); setPage('API keys') }}>Manage API key</button></div></div>}
  </div>
}

function pageDescription(page: Page) { return ({ Projects: 'Manage the projects that send events to PulseOps.', 'API keys': 'Control project credentials without exposing stored secrets.', Events: 'Inspect delivery state, event payloads, and processing timestamps.', 'Dead letter queue': 'Review events that exhausted their retry attempts.', Settings: 'Configure management access and send a test event.', Overview: '' })[page] }
function Metric({ label, value, change, icon, tone }: { label: string; value: number; change: string; icon: string; tone: string }) { return <div className="metric-card"><div className="metric-top"><span>{label}</span><i className={`metric-icon ${tone}`}>{icon}</i></div><b>{value.toLocaleString()}</b><small>{change}</small></div> }
function Health({ name, detail, healthy }: { name: string; detail: string; healthy: boolean }) { return <div className="health-row"><div><b>{name}</b><span>{detail}</span></div><i className={healthy ? '' : 'down'}>{healthy ? '✓' : '!'}</i></div> }
function EventTable({ events, projects, onSelect }: { events: PulseEvent[]; projects: Project[]; onSelect: (event: PulseEvent) => void }) { return <div className="table-wrap"><table><thead><tr><th>EVENT</th><th>PROJECT</th><th>STATUS</th><th>RECEIVED</th><th>PROCESSED AT</th><th/></tr></thead><tbody>{events.map(event => <tr key={event.id} onClick={() => onSelect(event)}><td><b>{event.eventType}</b><small className="mono">{event.id.slice(0, 8)}…</small></td><td>{projects.find(p => p.id === event.projectId)?.name ?? '—'}</td><td><Status status={event.status}/></td><td>{date(event.receivedAtUtc)}</td><td>{event.processedAtUtc ? date(event.processedAtUtc) : '—'}</td><td className="row-arrow">→</td></tr>)}{events.length === 0 && <tr><td colSpan={6}><Empty title="No events found" detail="Events will show here as they arrive."/></td></tr>}</tbody></table></div> }
function Status({ status }: { status: EventStatus }) { return <span className={`status-badge ${status.toLowerCase()}`}><i/>{status}</span> }
function Empty({ title, detail }: { title: string; detail: string }) { return <div className="empty"><div>◌</div><b>{title}</b><span>{detail}</span></div> }
function date(value: string) { return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value)) }
function formatPayload(payload: string) { try { return JSON.stringify(JSON.parse(payload), null, 2) } catch { return payload } }

export default App
