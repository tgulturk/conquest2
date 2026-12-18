import { ApiError } from '../api/client'
import type { components } from '../api/schema'

type Schemas = components['schemas']
export type Player = Schemas['AdminPlayer']
export type PlayerDetail = Schemas['AdminPlayerDetail']
export type PlayerPage = Schemas['AdminPlayerPage']
export type VillageDetail = Schemas['AdminVillage']
export type VillageRef = Schemas['AdminVillageRef']
export type Movement = Schemas['AdminMovement']
export type MovementPage = Schemas['AdminMovementPage']
export type Report = Schemas['AdminReport']
export type ReportPage = Schemas['AdminReportPage']
export type Resources = Schemas['AdminResources']
export type FeedbackPage = Schemas['AdminFeedbackPage']
export type BotPage = Schemas['AdminBotPage']
export type BotDetail = Schemas['AdminBotDetail']
type World = Schemas['AdminWorld']

const root = '/api/catalkopru'

let signedOut = () => {}
/** The panel's session can end at any time; every request that finds it gone calls this. */
export function onSignedOut(handler: () => void) {
  signedOut = handler
}

async function read<T>(response: Response): Promise<T> {
  if (response.status === 401) {
    signedOut()
    throw new ApiError(['AdminSignedOut'])
  }
  // A target that is gone comes back without a body.
  if (response.status === 404) throw new ApiError(['AdminNotFound'])
  if (response.status === 429) throw new ApiError(['TooManyRequests'])
  if (!response.ok) {
    const body = (await response.json().catch(() => null)) as Partial<Schemas['ErrorResponse']> | null
    throw new ApiError(body?.errors ?? ['Unknown'])
  }
  return (response.status === 204 ? undefined : await response.json()) as T
}

const get = async <T>(path: string) => read<T>(await fetch(root + path))

// The token from /api/auth/csrf belongs to a player and is refused here.
async function post(path: string, body?: object): Promise<void> {
  const { token } = await get<Schemas['CsrfResponse']>('/csrf')
  return read<void>(
    await fetch(root + path, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token },
      body: JSON.stringify(body ?? {}),
    }),
  )
}

export async function hasSession(): Promise<boolean> {
  const response = await fetch(`${root}/csrf`)
  if (response.status === 401) return false
  await read(response)
  return true
}

export async function login(userName: string, password: string): Promise<void> {
  // There is no admin session yet, so this one request takes the game's token.
  const { token } = await read<Schemas['CsrfResponse']>(await fetch('/api/auth/csrf'))
  const response = await fetch(`${root}/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token },
    body: JSON.stringify({ userName, password }),
  })
  // Here a 401 is a wrong password, not a session that ended.
  if (response.status === 401) throw new ApiError(['InvalidCredentials'])
  return read<void>(response)
}

export const logout = () => post('/logout')

export type PlayerSort = 'name' | 'online' | 'email' | 'registered' | 'villages' | 'lastLogin' | 'banned'
export const getPlayers = (search: string, page: number, sort: PlayerSort = 'name', desc = false) =>
  get<PlayerPage>(`/players?${new URLSearchParams({ search, page: String(page), sort, desc: String(desc) })}`)
export const getPlayer = (id: string) => get<PlayerDetail>(`/players/${id}`)
export const ban = (id: string, reason: string) => post(`/players/${id}/ban`, { reason: reason || null })
export const unban = (id: string) => post(`/players/${id}/unban`)
export const signOutPlayer = (id: string) => post(`/players/${id}/logout`)

export const getVillage = (id: string) => get<VillageDetail>(`/villages/${id}`)
export const setResources = (id: string, resources: Resources) => post(`/villages/${id}/resources`, resources)
export const setUnits = (id: string, units: number[]) => post(`/villages/${id}/units`, { units })
export const setBuildings = (id: string, buildings: { id: number; level: number }[]) =>
  post(`/villages/${id}/buildings`, { buildings })
export const finish = (id: string, queue: 'construction' | 'training' | 'research', orderId: number | string) =>
  post(`/villages/${id}/${queue}/${orderId}/finish`)

export const getMovements = (kind: string, player: string, page: number) =>
  get<MovementPage>(`/movements?${new URLSearchParams({ kind, player, page: String(page) })}`)
export const arrive = (id: number | string) => post(`/movements/${id}/arrive`)

export const getReports = (kind: string, player: string, page: number) =>
  get<ReportPage>(`/reports?${new URLSearchParams({ kind, player, page: String(page) })}`)

export const getFeedback = (page: number) => get<FeedbackPage>(`/feedback?page=${page}`)

export const getBots = (page: number) => get<BotPage>(`/bots?page=${page}`)
export const getBot = (id: string) => get<BotDetail>(`/bots/${id}`)
export const setTrusted = (id: string, trusted: boolean) => post(`/bots/${id}/trusted`, { trusted })

export type BotSettings = Schemas['AdminBotSettings']
export const getBotSettings = () => get<BotSettings>('/bot-settings')
export const setBotSettings = (settings: BotSettings) => post('/bot-settings', settings)

export const getWorld = () => get<World>('/world')
export const setSpeed = (speed: number) => post('/world/speed', { speed })

export type Exchange = Schemas['ExchangeSettings']
export const setExchange = (exchange: Exchange) => post('/world/exchange', exchange)
