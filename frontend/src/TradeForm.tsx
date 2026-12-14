import { useState } from 'react'
import { sendResources, type Village } from './api/client'
import { duration, resources } from './format'
import { tr } from './i18n/tr'
import TargetFields, { type Target } from './TargetFields'
import { useAction } from './useAction'

interface Props {
  village: Village
  /** Already chosen on the map; without it the form asks for coordinates. */
  target?: Target
  /** The player's other villages, offered as a shortcut for the coordinates. */
  others?: Village[]
  reload: () => Promise<void>
}

const empty = { wood: '', clay: '', iron: '' }

export default function TradeForm({ village, target, others = [], reload }: Props) {
  const { error, busy, run } = useAction(reload)
  const [x, setX] = useState('')
  const [y, setY] = useState('')
  const [load, setLoad] = useState(empty)
  const [sent, setSent] = useState(false)

  const to = target ?? { x: Number(x), y: Number(y) }
  const total = resources.reduce((sum, [key]) => sum + Number(load[key]), 0)
  const needed = Math.ceil(total / Number(village.merchants.capacity))
  const distance = Math.hypot(to.x - Number(village.x), to.y - Number(village.y))

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        setSent(false)
        void run(async () => {
          await sendResources(village.id, {
            x: to.x,
            y: to.y,
            wood: Number(load.wood),
            clay: Number(load.clay),
            iron: Number(load.iron),
          })
          setLoad(empty)
          setSent(true)
        })
      }}
    >
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {!target && others.length > 0 && (
        <div className="toolbar">
          {tr.ownVillages}:
          {others.map((other) => (
            <button
              key={other.id}
              type="button"
              onClick={() => {
                setX(String(other.x))
                setY(String(other.y))
              }}
            >
              {other.name} ({other.x}|{other.y})
            </button>
          ))}
        </div>
      )}
      <div className="fields">
        {!target && <TargetFields x={x} y={y} onX={setX} onY={setY} />}
        {resources.map(([key, label]) => (
          <label key={key}>
            {label}
            <input
              type="number"
              min="0"
              step="1"
              value={load[key]}
              onChange={(event) => setLoad((old) => ({ ...old, [key]: event.target.value }))}
            />
          </label>
        ))}
      </div>
      {total > 0 && (
        <p>
          {tr.merchants}: {needed} / {village.merchants.free}
          {(target || (x !== '' && y !== '')) && distance > 0 && (
            <>
              {' '}
              · {tr.travelTime}: {duration(Math.ceil(distance * Number(village.merchants.secondsPerField)))}
            </>
          )}
        </p>
      )}
      <button type="submit" disabled={busy}>
        {tr.send}
      </button>
      {sent && <p role="status">{tr.sentOff}</p>}
    </form>
  )
}
