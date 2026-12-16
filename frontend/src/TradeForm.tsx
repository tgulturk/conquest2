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
  submitLabel?: string
}

const empty = { wood: '', clay: '', iron: '' }

export default function TradeForm({ village, target, others = [], reload, submitLabel = tr.send }: Props) {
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
      className="market"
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
      {!target && (
        <fieldset className="market-card">
          <legend>{tr.sendWhere}</legend>
          <div className="market-where">
          {others.length > 0 && (
            <select
              aria-label={tr.ownVillages}
              // Follows the coordinates, so typing others by hand clears the choice.
              value={others.find((other) => x === String(other.x) && y === String(other.y))?.id ?? ''}
              onChange={(event) => {
                const other = others.find((v) => v.id === event.target.value)
                setX(other ? String(other.x) : '')
                setY(other ? String(other.y) : '')
              }}
            >
              <option value="">{tr.ownVillages}</option>
              {others.map((other) => (
                <option key={other.id} value={other.id}>
                  {other.name} ({other.x}|{other.y})
                </option>
              ))}
            </select>
          )}
          <TargetFields x={x} y={y} onX={setX} onY={setY} />
          </div>
        </fieldset>
      )}
      <fieldset className="market-card">
        <legend>{tr.sendWhat}</legend>
        {resources.map(([key, label]) => (
          <div key={key} className="market-amount">
            <img src={`/assets/hud/icon-${key}.webp`} alt="" />
            <label htmlFor={`send-${key}`}>
              {label}
              <small>
                {tr.inStore}: {Math.floor(Number(village.resources[key]))}
              </small>
            </label>
            <span className="unit-count">
              <input
                id={`send-${key}`}
                type="number"
                min="0"
                step="1"
                placeholder="0"
                value={load[key]}
                onChange={(event) => setLoad((old) => ({ ...old, [key]: event.target.value }))}
              />
              <button
                type="button"
                onClick={() => {
                  // What the village has, and what the free merchants can still carry beside the other two.
                  const room = Number(village.merchants.free) * Number(village.merchants.capacity) - (total - Number(load[key]))
                  const most = Math.max(0, Math.min(Math.floor(Number(village.resources[key])), room))
                  setLoad((old) => ({ ...old, [key]: String(most) }))
                }}
              >
                {tr.max}
              </button>
            </span>
          </div>
        ))}
      </fieldset>
      {total > 0 && (
        <p className="market-summary">
          <span>
            {tr.merchants}: <b>{needed}</b> / {village.merchants.free}
          </span>
          {(target || (x !== '' && y !== '')) && distance > 0 && (
            <span>
              {tr.travelTime}: <b>{duration(Math.ceil(distance * Number(village.merchants.secondsPerField)))}</b>
            </span>
          )}
        </p>
      )}
      <button type="submit" disabled={busy}>
        {submitLabel}
      </button>
      {sent && <p role="status">{tr.sentOff}</p>}
    </form>
  )
}
