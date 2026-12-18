import type { Village } from './api/client'
import { tr } from './i18n/tr'

export const resources = [
  ['wood', tr.wood],
  ['clay', tr.clay],
  ['iron', tr.iron],
] as const

type Amounts = Record<(typeof resources)[number][0], number | string>

export const amounts = (value: Amounts) =>
  resources.map(([key, label]) => `${label} ${Math.floor(Number(value[key]))}`).join(' · ')

export function duration(seconds: number): string {
  const total = Math.ceil(seconds)
  const part = (value: number) => String(value).padStart(2, '0')
  return `${part(Math.floor(total / 3600))}:${part(Math.floor(total / 60) % 60)}:${part(total % 60)}`
}

const dateTimeFormat = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'short', timeStyle: 'short' })

/** "16.12.2026 14:05", in the player's own time zone. Rounded up to the minute, so it is never too early. */
export const dateTime = (iso: string) => dateTimeFormat.format(Math.ceil(Date.parse(iso) / 60_000) * 60_000)

/** "Baltacı 30, Casus 2" from counts listed unit 1 first. */
export const army = (units: (number | string)[]) =>
  units
    .map((count, i) => (Number(count) > 0 ? `${tr.unitNames[i + 1]} ${count}` : ''))
    .filter(Boolean)
    .join(', ') || tr.none

/** Which building trains which unit, for showing only; the server enforces it. */
export const unitBuilding: Record<number, number> = { 1: 8, 2: 8, 3: 8, 4: 9, 5: 9, 6: 9, 7: 13, 8: 14, 9: 14, 10: 1 }

/** The same arithmetic as the server, for display only. The server decides what can be spent. */
export function stockAt(village: Village, key: (typeof resources)[number][0], elapsed: number) {
  const amount = Number(village.resources[key])
  const produced = amount + (Number(village.perHour[key]) * elapsed) / 3600
  return Math.floor(Math.max(amount, Math.min(Number(village.capacity), produced)))
}
