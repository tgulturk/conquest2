import { sql } from './stack.ts'

// Construction and marches that take minutes finish in seconds.
export default function setup() {
  sql('update "Worlds" set "Speed" = 1000')
}
