import { useState, type CSSProperties } from 'react'
import { simulate, type Village } from './api/client'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import Notice from './Notice'

type Result = Awaited<ReturnType<typeof simulate>>
type Counts = Record<number, string>

/** What catapults may aim at: everything but the main building, the workshop and the hidden store. */
const shootable = Object.keys(tr.buildingNames)
  .map(Number)
  .filter((id) => ![1, 14, 15].includes(id))

// Catapults aimed at the wall hit what the rams left of it, so the wall's own line tells both.
const wallId = '11'

const t = tr.simulator
const reload = () => Promise.resolve()

/** A battle worked out by the server with the rules of a real attack, between armies typed in here. */
export default function Simulator({ village }: { village: Village }) {
  const { error, busy, run, clear } = useAction(reload)
  const [attacker, setAttacker] = useState<Counts>({})
  const [defender, setDefender] = useState<Counts>({})
  const [wall, setWall] = useState('')
  const [luck, setLuck] = useState('')
  const [aim, setAim] = useState('')
  const [level, setLevel] = useState('')
  // Kept with the numbers it was worked out from, so editing a field does not relabel an old result.
  const [shown, setShown] = useState<{ result: Result; attacker: number[]; defender: number[]; wall: number; aim: string; level: number }>()

  // The settler fights nothing, so it has no column; the army still counts it, as none.
  const ids = village.units.map((unit) => Number(unit.id)).filter((id) => id !== 10)
  const army = (counts: Counts) => village.units.map((unit) => Number(counts[Number(unit.id)] ?? 0))
  const home = () =>
    Object.fromEntries(
      village.units.filter((unit) => ids.includes(Number(unit.id))).map((unit) => [Number(unit.id), Number(unit.home) > 0 ? String(unit.home) : '']),
    )

  // A result belongs to the numbers it was worked out from; changing any of them takes it away.
  const edit =
    <T,>(set: (value: T) => void) =>
    (value: T) => {
      set(value)
      setShown(undefined)
    }

  // Units run along one axis and the six lines along the other; the stylesheet swaps the two on a narrow screen.
  const at = (unit: number, line: number) => ({ '--u': unit + 2, '--k': line + 2 }) as CSSProperties
  const sides = [
    { side: t.attacker, counts: attacker, set: setAttacker, losses: shown?.result.attackerLosses, sent: shown?.attacker },
    { side: t.defender, counts: defender, set: setDefender, losses: shown?.result.defenderLosses, sent: shown?.defender },
  ]

  return (
    <form
      className="simulator"
      onSubmit={(event) => {
        event.preventDefault()
        void run(async () => {
          setShown(undefined)
          const request = { attacker: army(attacker), defender: army(defender), wallLevel: Number(wall) }
          const result = await simulate({
            ...request,
            luck: Number(luck),
            targetBuildingId: aim ? Number(aim) : undefined,
            targetLevel: aim ? Number(aim === wallId ? wall : level) : undefined,
          })
          setShown({ result, attacker: request.attacker, defender: request.defender, wall: request.wallLevel, aim, level: Number(level) })
        })
      }}
    >
      {error && (
        <Notice message={error} onClose={clear} />
      )}
      <div className="sim-grid">
        {ids.map((id, i) => (
          <img key={id} style={at(i, -1)} src={`/assets/panel/unit-${id}.webp`} alt={tr.unitNames[id]} title={tr.unitNames[id]} />
        ))}
        {sides.map(({ side, counts, set, losses, sent }, s) => [
          ...[side, t.fallen, t.left].map((label, line) => (
            <span key={`${side}-${line}`} className={line ? 'sim-label sub' : 'sim-label'} style={at(-1, s * 3 + line)}>
              {label}
            </span>
          )),
          ...ids.flatMap((id, i) => [
            <input
              key={`${side}-${id}`}
              style={at(i, s * 3)}
              type="number"
              min="0"
              max="1000000"
              placeholder="0"
              aria-label={`${side}: ${tr.unitNames[id]}`}
              title={tr.unitNames[id]}
              value={counts[id] ?? ''}
              onChange={(event) => {
                const { value } = event.target
                set((old) => ({ ...old, [id]: value }))
                setShown(undefined)
              }}
            />,
            <output key={`${side}-${id}-lost`} className={losses && Number(losses[i]) > 0 ? 'lost' : undefined} style={at(i, s * 3 + 1)}>
              {losses && sent && sent[i] > 0 ? losses[i] : '–'}
            </output>,
            <output key={`${side}-${id}-left`} style={at(i, s * 3 + 2)}>
              {losses && sent && sent[i] > 0 ? sent[i] - Number(losses[i]) : '–'}
            </output>,
          ]),
        ])}
      </div>
      <div className="sim-options">
        <label>
          {t.wall}
          <input type="number" min="0" placeholder="0" value={wall} onChange={(event) => edit(setWall)(event.target.value)} />
        </label>
        <label>
          {t.luck}
          <input type="number" min="-25" max="25" placeholder="0" value={luck} onChange={(event) => edit(setLuck)(event.target.value)} />
        </label>
        <label>
          {tr.catapultTarget}
          <select value={aim} onChange={(event) => edit(setAim)(event.target.value)}>
            <option value="">{t.noTarget}</option>
            {shootable.map((id) => (
              <option key={id} value={id}>
                {tr.buildingNames[id]}
              </option>
            ))}
          </select>
        </label>
        {aim && aim !== wallId && (
          <label>
            {t.targetLevel}
            <input type="number" min="0" placeholder="0" value={level} onChange={(event) => edit(setLevel)(event.target.value)} />
          </label>
        )}
      </div>
      <div className="simulator-actions">
        <button type="submit" className="primary" disabled={busy}>
          {t.calculate}
        </button>
        <button type="button" onClick={() => edit(setAttacker)(home())}>
          {t.fillHome}
        </button>
        <button
          type="button"
          onClick={() => {
            setAttacker({})
            setDefender({})
            setWall('')
            setLuck('')
            setAim('')
            setLevel('')
            setShown(undefined)
          }}
        >
          {t.clear}
        </button>
      </div>
      {shown && (
        <p className="simulator-result" aria-live="polite">
          <strong>{shown.result.attackerWon ? t.won : t.lost}</strong>
          <span>
            {t.loot}: {shown.result.lootCapacity}
          </span>
          {shown.wall > 0 && (
            <span>
              {t.wall}: {shown.wall} → {shown.result.wallAfter}
            </span>
          )}
          {shown.aim && shown.aim !== wallId && (
            <span>
              {tr.buildingNames[Number(shown.aim)]}: {shown.level} → {shown.result.targetAfter}
            </span>
          )}
        </p>
      )}
    </form>
  )
}
