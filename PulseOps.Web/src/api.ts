import axios from 'axios'

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:8080',
  timeout: 15000,
})

api.interceptors.request.use((config) => {
  const adminKey = sessionStorage.getItem('pulseops.adminKey')
  if (adminKey) config.headers.set('X-Admin-Key', adminKey)
  return config
})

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
