import { deletePushSubscription, getPushKey, savePushSubscription } from './api/client'
import type { tr } from './i18n/tr'

export type PushKind = keyof typeof tr.push.kinds

/** False in browsers without Web Push, which includes an iPhone until the game is on its home screen. */
export const pushSupported = () =>
  'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window

async function current(): Promise<PushSubscription | null> {
  if (!pushSupported()) return null
  const registration = await navigator.serviceWorker.getRegistration('/')
  return (await registration?.pushManager.getSubscription()) ?? null
}

/** Has to be called from a click: browsers only ask for permission then. False when the player says no. */
export async function enablePush(): Promise<boolean> {
  if ((await Notification.requestPermission()) !== 'granted') return false

  await navigator.serviceWorker.register('/sw.js')
  const registration = await navigator.serviceWorker.ready
  const subscription = await registration.pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: await getPushKey(),
  })
  try {
    await save(subscription)
  } catch (error) {
    await subscription.unsubscribe()
    throw error
  }
  return true
}

/** Hands this browser's subscription to whoever is signed in: the last player's session may have ended without a logout. */
export async function claimPush(): Promise<string[] | null> {
  const subscription = await current()
  return subscription ? save(subscription) : null
}

export async function setMutedPush(muted: string[]): Promise<string[] | null> {
  const subscription = await current()
  return subscription ? save(subscription, muted) : null
}

function save(subscription: PushSubscription, muted?: string[]) {
  const { endpoint, keys } = subscription.toJSON()
  return savePushSubscription({ endpoint, p256dh: keys?.p256dh, auth: keys?.auth, muted })
}

export async function disablePush(): Promise<void> {
  const subscription = await current()
  if (!subscription) return
  // The browser first: once it has let go, nothing arrives even if the server is not reached.
  await subscription.unsubscribe()
  await deletePushSubscription(subscription.endpoint)
}
