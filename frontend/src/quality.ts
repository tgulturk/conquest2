// Which copies of the heavy pictures the game loads. The choice is kept per device, and changing it
// reloads the page, so it stays the same for the life of the page.

export type QualityChoice = 'auto' | 'high' | 'mid' | 'low'
type Quality = Exclude<QualityChoice, 'auto'>

const CHOICE_KEY = 'pictureQuality'
const MEASURED_KEY = 'pictureQualityMeasured'
/** A measurement holds for a week: measuring costs a download, and another result means other pictures to download. */
const MEASURED_FOR_MS = 7 * 24 * 60 * 60 * 1000

/** Without the Network Information API, a picture of about 90 KB is timed: past the first limit is medium, past the second low. */
const PROBE = '/assets/low/scene/wall-3.webp'
const PROBE_MID_MS = 300
const PROBE_MS = 700

interface Connection {
  type?: string
  saveData?: boolean
  effectiveType?: string
  downlink?: number
}

let detected: Quality = 'high'
let current: Quality = 'high'

function stored(storage: () => Storage, key: string): string | null {
  try {
    return storage().getItem(key)
  } catch {
    return null
  }
}

function store(storage: () => Storage, key: string, value: string) {
  try {
    storage().setItem(key, value)
  } catch {
    // Storage is blocked: the choice lasts until the page is left.
  }
}

async function measure(): Promise<Quality> {
  // Mobile data is paid for, however fast it is. Only some browsers say so: Chrome on Android does, Safari does not.
  const connection = (navigator as Navigator & { connection?: Connection }).connection
  if (connection?.type === 'cellular') return 'low'

  // Chromium knows the speed of the connection.
  if (connection?.effectiveType) {
    const downlink = connection.downlink ?? 10
    if (connection.saveData || connection.effectiveType !== '4g' || downlink < 2) return 'low'
    return downlink < 5 ? 'mid' : 'high'
  }

  // Safari and Firefox do not: time a download, once a week.
  const [before, at] = (stored(() => localStorage, MEASURED_KEY) ?? '').split(' ')
  if ((before === 'high' || before === 'mid' || before === 'low') && Date.now() - Number(at) < MEASURED_FOR_MS) return before
  let result: Quality
  const start = performance.now()
  try {
    const response = await fetch(PROBE, { cache: 'no-store', signal: AbortSignal.timeout(PROBE_MS) })
    if (!response.ok) return 'high'
    await response.arrayBuffer()
    result = performance.now() - start > PROBE_MID_MS ? 'mid' : 'high'
  } catch (error) {
    // Only running out of time says anything about the speed.
    if (!(error instanceof DOMException) || !['TimeoutError', 'AbortError'].includes(error.name)) return 'high'
    result = 'low'
  }
  store(() => localStorage, MEASURED_KEY, `${result} ${Date.now()}`)
  return result
}

export function qualityChoice(): QualityChoice {
  const value = stored(() => localStorage, CHOICE_KEY)
  return value === 'high' || value === 'mid' || value === 'low' ? value : 'auto'
}

export function detectedQuality(): Quality {
  return detected
}

export function chooseQuality(choice: QualityChoice) {
  store(() => localStorage, CHOICE_KEY, choice)
  window.location.reload()
}

/** Settles the quality. Call once, before anything is drawn. */
export async function initQuality() {
  const choice = qualityChoice()
  // With a fixed choice there is nothing to wait for.
  if (choice === 'auto') detected = await measure()
  current = choice === 'auto' ? detected : choice
  document.documentElement.dataset.quality = current
}

/** The path to load a picture from. Only the folders that scripts/make-low-images.py copies have a low version. */
export function pictureSrc(path: string): string {
  if (current === 'high') return path
  return path
    .replace(/^\/assets\/(bg\/village_base\.webp|scene\/|buildings\/)/, `/assets/${current}/$1`)
    .replace(/^\/map\//, `/map/${current}/`)
}
