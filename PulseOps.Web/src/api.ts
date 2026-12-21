import axios from 'axios'

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '/',
  timeout: 15000,
  // Refresh, logout, and session creation use the HttpOnly refresh cookie.
  withCredentials: true,
})

let accessToken: string | null = null
let refreshInFlight: Promise<string | null> | null = null
export const setAccessToken = (token: string | null) => { accessToken = token }

api.interceptors.request.use((config) => {
  const apiKeyIngestion = config.method?.toLowerCase() === 'post' && config.url === '/api/events'
  if (accessToken && !apiKeyIngestion && !config.url?.startsWith('/api/admin')) config.headers.set('Authorization', `Bearer ${accessToken}`)
  if (config.url?.startsWith('/api/admin')) {
    const adminKey = sessionStorage.getItem('pulseops.adminKey')
    if (adminKey) config.headers.set('X-Admin-Key', adminKey)
  }
  return config
})

api.interceptors.response.use(response => response, async error => {
  const original = error.config as (typeof error.config & { _retried?: boolean }) | undefined
  if (error.response?.status !== 401 || !original || original._retried || original.url?.startsWith('/api/auth/') || original.url?.startsWith('/api/admin') || (original.method?.toLowerCase() === 'post' && original.url === '/api/events')) throw error
  original._retried = true
  refreshInFlight ??= api.post<{ accessToken: string }>('/api/auth/refresh').then(result => {
    setAccessToken(result.data.accessToken)
    return result.data.accessToken
  }).catch(() => { setAccessToken(null); return null }).finally(() => { refreshInFlight = null })
  const token = await refreshInFlight
  if (!token) throw error
  original.headers.set('Authorization', `Bearer ${token}`)
  return api(original)
})

export type AuthUser = { id: string; email: string }

export type EventStatus = 'Pending' | 'Processing' | 'Processed' | 'Failed'
export type PulseEvent = {
  id: string
  projectId: string
  eventType: string
  payload: string
  status: EventStatus
  receivedAtUtc: string
  processedAtUtc: string | null
}
export type Project = { id: string; name: string; description: string; createdAtUtc: string }
export type DashboardSummary = {
  totalEvents: number
  processedEvents: number
  pendingEvents: number
  failedEvents: number
  successRatePercent: number
  recentEvents: PulseEvent[]
}
export type DeadLetter = { id: string; fields: Record<string, string> }
