import { ApiError } from './api/client'
import { tr } from './i18n/tr'

export function errorText(error: unknown): string {
  if (!(error instanceof ApiError)) return tr.serverDown
  return error.codes.map((code) => tr.errors[code] ?? tr.errors.Unknown).join(' ')
}
