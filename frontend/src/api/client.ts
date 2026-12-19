import { askForProof } from '../challenge'
import type { components } from './schema'

type Schemas = components['schemas']
export type Village = Schemas['VillageResponse']
export type Report = Schemas['ReportResponse']
export type TradeReport = Schemas['TradeReportResponse']
export type TradeOffer = Schemas['TradeOfferResponse']
export type MapState = Schemas['MapState']
export type MapVillage = Schemas['MapVillage']
export type ObeliskInfo = Schemas['ObeliskInfo']
export type Ranking = Schemas['Ranking']
export type PlayerProfile = Schemas['PlayerProfile']
export type OwnProfile = Schemas['OwnProfile']
export type Notices = Schemas['Notices']
export type MailItem = Schemas['MailItem']
export type Account = Schemas['AccountDetails']
export type ClanDetails = Schemas['ClanDetails']
export type ClanProfile = Schemas['ClanProfile']
export type ClanRanking = Schemas['ClanRanking']
export type ClanInvite = Schemas['ClanInviteItem']
export type ChatState = Schemas['ChatState']
export type ChatLine = Schemas['ChatLine']
export type Mailbox = 'Inbox' | 'Outbox' | 'Trash'
export type ReportKind = 'reports' | 'trade-reports'

export class ApiError extends Error {
  readonly codes: string[]

  constructor(codes: string[]) {
    super(codes.join(', '))
    this.codes = codes
  }
}

// The game was closed for maintenance while this page was open: a reload lands on the countdown.
// Once per ten seconds at most, so that a closed game without a launch time cannot make a loop.
function reloadOnClosedGame() {
  const last = Number(sessionStorage.getItem('closedReloadAt') ?? 0)
  if (Date.now() - last < 10_000) return
  sessionStorage.setItem('closedReloadAt', String(Date.now()))
  window.location.reload()
}

async function read<T>(response: Response): Promise<T> {
  if (response.status === 429) throw new ApiError(['TooManyRequests'])

  if (!response.ok) {
    const body = (await response.json().catch(() => null)) as Partial<Schemas['ErrorResponse']> | null
    const errors = body?.errors ?? ['Unknown']
    if (errors.includes('NotLaunched')) reloadOnClosedGame()
    throw new ApiError(errors)
  }

  return (response.status === 204 ? undefined : await response.json()) as T
}

// A fresh token each time: it is tied to who is signed in, which login and logout change.
async function send<T = void>(
  method: 'POST' | 'DELETE' | 'PUT' | 'PATCH',
  url: string,
  body?: object,
  headers: Record<string, string> = {},
  proved = false,
): Promise<T> {
  const { token } = await read<Schemas['CsrfResponse']>(await fetch('/api/auth/csrf'))

  try {
    return await read<T>(
      await fetch(url, {
        method,
        headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token, ...headers },
        body: body && JSON.stringify(body),
      }),
    )
  } catch (caught) {
    // The server wants proof that somebody is at the screen. Ask once, then send the same thing again.
    if (!proved && caught instanceof ApiError && caught.codes.includes('ChallengeRequired')) {
      const siteKey = await getTurnstileKey()
      if (siteKey) {
        await send('POST', '/api/challenge', undefined, withToken(await askForProof(siteKey)), true)
        return send<T>(method, url, body, headers, true)
      }
    }
    throw caught
  }
}

const post = (url: string, body: object = {}) => send('POST', url, body)

// Cloudflare Turnstile's answer, when the server asks for one. Sent as a header so the forms stay as they are.
const withToken = (token?: string) => (token ? { 'X-Turnstile-Token': token } : {})

/** The widget's public key; null while the server has Turnstile off. */
export const getTurnstileKey = async () =>
  (await read<Schemas['TurnstileResponse']>(await fetch('/api/auth/turnstile'))).siteKey ?? null

/** Tells the server that somebody is at the screen. A program that plays through the API never sends it. */
export const beat = () => post('/api/telemetry/beat')

export type Launch = { at: string | null; open: boolean }

/** When the game opens. Until then nobody can register or sign in. */
export async function getLaunch(): Promise<Launch> {
  return read(await fetch('/api/launch'))
}

/** Returns null when nobody is signed in. */
export async function getMe(): Promise<Schemas['MeResponse'] | null> {
  const response = await fetch('/api/auth/me')
  return response.status === 401 ? null : read(response)
}

/**
 * What the server told, with its bait taken out before anything draws it: movements with a negative id are
 * made-up attacks, and a village that carries a stock was told a made-up one in place of it. Every part of the
 * page gets its villages from here, so nothing else needs to know.
 */
export function withoutBait(villages: Village[]): Village[] {
  return villages.map(({ stock, ...village }) => ({
    ...village,
    resources: stock ?? village.resources,
    movements: village.movements.filter((march) => Number(march.id) >= 0),
  }))
}

export const getVillages = async () => withoutBait(await read<Village[]>(await fetch('/api/villages')))

export const register = (request: Schemas['RegisterRequest'], token?: string) =>
  send('POST', '/api/auth/register', request, withToken(token))
export const confirmEmail = (request: Schemas['ConfirmEmailRequest']) => post('/api/auth/confirm-email', request)
export const resendConfirmation = (email: string) => post('/api/auth/resend-confirmation', { email })
export const login = (request: Schemas['LoginRequest'], token?: string) =>
  send('POST', '/api/auth/login', request, withToken(token))
export const logout = () => post('/api/auth/logout')
export const getPushKey = async () =>
  (await read<Schemas['PushKeyResponse']>(await fetch('/api/push/key'))).publicKey
/** Returns the kinds of notification this browser has switched off. */
export const savePushSubscription = async (request: Schemas['PushSubscribeRequest']) =>
  (await send<Schemas['PushSubscriptionResponse']>('PUT', '/api/push/subscription', request)).muted
export const deletePushSubscription = (endpoint: string) => send('DELETE', '/api/push/subscription', { endpoint })
export const forgotPassword = (email: string) => post('/api/auth/forgot-password', { email })
export const resetPassword = (request: Schemas['ResetPasswordRequest']) => post('/api/auth/reset-password', request)

export const build = (villageId: string, buildingId: number) =>
  post(`/api/villages/${villageId}/constructions`, { buildingId })
export const cancelConstruction = (villageId: string, orderId: number) =>
  send('DELETE', `/api/villages/${villageId}/constructions/${orderId}`)

export const getReports = async () => read<Report[]>(await fetch('/api/reports'))
export const train = (villageId: string, unitId: number, count: number) =>
  post(`/api/villages/${villageId}/trainings`, { unitId, count })
export const cancelTraining = (villageId: string, orderId: number) =>
  send('DELETE', `/api/villages/${villageId}/trainings/${orderId}`)
export const startResearch = (villageId: string, unitId: number) =>
  post(`/api/villages/${villageId}/researches`, { unitId })
export const cancelResearch = (villageId: string, orderId: number) =>
  send('DELETE', `/api/villages/${villageId}/researches/${orderId}`)
export const attack = (villageId: string, request: Schemas['AttackRequest']) =>
  post(`/api/villages/${villageId}/attacks`, request)
export const recall = (villageId: string, movementId: number) =>
  send('DELETE', `/api/villages/${villageId}/attacks/${movementId}`)
/** Sends the village's settler to found a village on the empty clearing at (x, y). */
export const foundVillage = (villageId: string, request: Schemas['FoundRequest']) =>
  post(`/api/villages/${villageId}/foundings`, request)
export const simulate = (request: Schemas['SimulationRequest']) =>
  send<Schemas['SimulationResponse']>('POST', '/api/simulations', request)
export const support = (villageId: string, request: Schemas['SupportRequest']) =>
  post(`/api/villages/${villageId}/supports`, request)
/** The home village calls its troops back from where they stand. */
export const callBack = (villageId: string, stationedId: number) =>
  send('DELETE', `/api/villages/${villageId}/stationed/${stationedId}`)
/** The host village sends another village's troops away. */
export const sendAway = (villageId: string, stationedId: number) =>
  post(`/api/villages/${villageId}/guests/${stationedId}/dismissals`)
export const getMap = async () => read<MapState>(await fetch('/api/map'))
export const getObelisk = async () => read<ObeliskInfo>(await fetch('/api/obelisk'))
export const getTradeReports = async () => read<TradeReport[]>(await fetch('/api/trade-reports'))
export const sendResources = (villageId: string, request: Schemas['TradeRequest']) =>
  post(`/api/villages/${villageId}/trades`, request)
export const getTradeOffers = async (villageId: string) =>
  read<TradeOffer[]>(await fetch(`/api/villages/${villageId}/trade-offers`))
export const createTradeOffer = (villageId: string, request: Schemas['TradeOfferRequest']) =>
  post(`/api/villages/${villageId}/trade-offers`, request)
export const withdrawTradeOffer = (villageId: string, offerId: number) =>
  send('DELETE', `/api/villages/${villageId}/trade-offers/${offerId}`)
export const acceptTradeOffer = (villageId: string, offerId: number) =>
  post(`/api/villages/${villageId}/trade-offers/${offerId}/acceptances`)
export const exchangeResources = (villageId: string, request: Schemas['SwapRequest']) =>
  post(`/api/villages/${villageId}/exchange`, request)
export const recallTrade = (villageId: string, tripId: number) =>
  send('DELETE', `/api/villages/${villageId}/trades/${tripId}`)

const get = async <T>(url: string) => read<T>(await fetch(url))

export const getNews = () => get<Schemas['NewsItem'][]>('/api/news')
export const getRankings = () => get<Ranking[]>('/api/rankings')
export const getPlayer = (name: string) => get<PlayerProfile>(`/api/players/${encodeURIComponent(name)}`)
export const getNotices = () => get<Notices>('/api/notices')

export const getMessages = (box: Mailbox) => get<MailItem[]>(`/api/messages/${box}`)
export const sendMessage = (request: Schemas['MessageRequest']) => post('/api/messages', request)
export const sendFeedback = (request: Schemas['FeedbackRequest']) => post('/api/feedback', request)
export const readMessages = (ids: number[]) => post('/api/messages/read', { ids })
export const restoreMessages = (ids: number[]) => post('/api/messages/restore', { ids })
export const deleteMessages = (box: Mailbox, ids: number[]) => post(`/api/messages/${box}/delete`, { ids })

export const readReports = (kind: ReportKind, ids: number[]) => post(`/api/${kind}/read`, { ids })
export const deleteReports = (kind: ReportKind, ids: number[]) => post(`/api/${kind}/delete`, { ids })

export const getOwnProfile = () => get<OwnProfile>('/api/profile')
export const setAbout = (about: string) => send('PUT', '/api/profile/about', { about })
/** `image` is the picture's bytes in base64. */
export const setAvatar = (image: string) => send('PUT', '/api/profile/avatar', { image })
export const deleteAvatar = () => send('DELETE', '/api/profile/avatar')
export const avatarUrl = (name: string, version: number | string) =>
  `/api/players/${encodeURIComponent(name)}/avatar?v=${version}`
export const getAccount = () => get<Account>('/api/account')
export const changePassword = (request: Schemas['ChangePasswordRequest']) => post('/api/account/password', request)
export const changeEmail = (request: Schemas['ChangeEmailRequest']) => post('/api/account/email', request)
export const confirmEmailChange = (request: Schemas['ConfirmEmailChangeRequest']) =>
  post('/api/auth/confirm-email-change', request)
export const deleteAccount = (password: string) => post('/api/account/delete', { password })

/** Roles and kinds of relation, as the server numbers them. */
export const ClanRole = { Member: 0, Officer: 1, Leader: 2 } as const
export const Diplomacy = { Ally: 0, Enemy: 1 } as const

/** Null when the player is in no clan. */
export async function getMyClan(): Promise<ClanDetails | null> {
  const response = await fetch('/api/clans/mine')
  return response.status === 404 ? null : read<ClanDetails>(response)
}
export const getClan = (id: string) => get<ClanProfile>(`/api/clans/${id}`)
export const getClanRankings = () => get<ClanRanking[]>('/api/clan-rankings')
export const getInvites = () => get<ClanInvite[]>('/api/invites')
export const createClan = (name: string, tag: string) => post('/api/clans', { name, tag })
export const describeClan = (description: string) => send('PATCH', '/api/clans/mine', { description })
export const disbandClan = () => send('DELETE', '/api/clans/mine')
export const inviteToClan = (player: string) => post('/api/clans/mine/invites', { player })
export const removeInvite = (id: number) => send('DELETE', `/api/invites/${id}`)
export const acceptInvite = (id: number) => post(`/api/invites/${id}/accept`)
export const leaveClan = () => post('/api/clans/mine/leave')
export const kickMember = (userId: string) => send('DELETE', `/api/clans/mine/members/${userId}`)
export const setRole = (userId: string, role: number) => send('PUT', `/api/clans/mine/members/${userId}/role`, { role })
export const transferClan = (userId: string) => post('/api/clans/mine/transfer', { userId })
/** A null kind goes back to neutral. */
export const setRelation = (clanId: string, kind: number | null) =>
  send('PUT', `/api/clans/mine/relations/${clanId}`, { kind })
export const acceptAlliance = (clanId: string) => post(`/api/clans/mine/relations/${clanId}/accept`)
export const getChat = async (after = 0) => read<ChatState>(await fetch(`/api/clans/mine/chat?after=${after}`))
export const say = (text: string) => post('/api/clans/mine/chat', { text })
export const deleteChatLine = (id: number) => send('DELETE', `/api/clans/mine/chat/${id}`)
export const pinChatLine = (id: number | null) =>
  id === null ? send('DELETE', '/api/clans/mine/chat/pin') : send('PUT', `/api/clans/mine/chat/pin/${id}`)
