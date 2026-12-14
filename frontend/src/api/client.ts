import type { paths } from './schema'

export type Health = paths['/api/health']['get']['responses']['200']['content']['application/json']

export async function getHealth(signal?: AbortSignal): Promise<Health> {
  const response = await fetch('/api/health', { signal })

  // 503 carries the same body and means the API is up but the database is not.
  if (response.ok || response.status === 503) {
    return (await response.json()) as Health
  }

  throw new Error(`Health check failed with status ${response.status}`)
}
