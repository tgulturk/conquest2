import { execFileSync } from 'node:child_process'

/** Runs SQL against the database of the e2e stack and returns the unaligned output. */
export function sql(query: string): string {
  return execFileSync(
    'docker',
    ['exec', '-i', 'conquest-e2e-postgres-1', 'psql', '-U', 'conquest', '-d', 'conquest', '-tA', '-v', 'ON_ERROR_STOP=1'],
    { input: query, encoding: 'utf8' },
  ).trim()
}
