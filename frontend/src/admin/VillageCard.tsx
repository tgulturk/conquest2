import { useState } from 'react'
import { Link } from 'react-router'
import { errorText } from '../errorText'
import { army, resources } from '../format'
import { tr } from '../i18n/tr'
import { getVillage, setBuildings, setResources, setUnits, type VillageDetail } from './api'
import { useLive } from './hooks'
import { VillageLink } from './shared'

const buildingIds = Object.keys(tr.buildingNames).map(Number)
const unitIds = Object.keys(tr.unitNames).map(Number)

const same = (a: string[], b: string[]) => a.every((value, i) => Number(value) === Number(b[i]))

function Field({
  label,
  value,
  changed,
  onChange,
}: {
  label: string
  value: string
  changed: boolean
  onChange: (value: string) => void
}) {
  return (
    <label className={changed ? 'admin-field changed' : 'admin-field'}>
      <span>{label}</span>
      <input
        type="number"
        inputMode="numeric"
        min={0}
        step={1}
        required
        value={value}
        onChange={(event) => onChange(event.target.value)}
      />
    </label>
  )
}

/**
 * One group of numbers with its own save button. It is filled once from the village; the refresh that follows
 * every few seconds does not undo typing, and saving one group leaves the others alone.
 */
function Section({
  title,
  labels,
  initial,
  save,
  reload,
}: {
  title: string
  labels: string[]
  initial: string[]
  save: (values: number[], changed: boolean[]) => Promise<void>
  reload: () => void
}) {
  const [base, setBase] = useState(initial)
  const [draft, setDraft] = useState(initial)
  const [state, setState] = useState({ busy: false, error: '', saved: false })
  const dirty = !same(draft, base)

  async function submit() {
    setState({ busy: true, error: '', saved: false })
    try {
      await save(
        draft.map(Number),
        draft.map((value, i) => Number(value) !== Number(base[i])),
      )
      setBase(draft)
      setState({ busy: false, error: '', saved: true })
      reload()
    } catch (caught) {
      setState({ busy: false, error: errorText(caught), saved: false })
    }
  }

  return (
    <form
      className="admin-editor"
      onSubmit={(event) => {
        event.preventDefault()
        void submit()
      }}
    >
      <h4>{title}</h4>
      <div className="admin-fields">
        {labels.map((label, i) => (
          <Field
            key={label}
            label={label}
            value={draft[i]}
            changed={Number(draft[i]) !== Number(base[i])}
            onChange={(value) => {
              setState({ busy: false, error: '', saved: false })
              setDraft(draft.map((v, j) => (j === i ? value : v)))
            }}
          />
        ))}
      </div>
      <div className="admin-savebar">
        <button type="submit" disabled={!dirty || state.busy}>
          {tr.save}
        </button>
        <button type="button" disabled={!dirty || state.busy} onClick={() => setDraft(base)}>
          {tr.admin.reset}
        </button>
        {state.saved && <span className="admin-ok">{tr.admin.saved}</span>}
        {state.error && (
          <span className="error" role="alert">
            {state.error}
          </span>
        )}
      </div>
    </form>
  )
}

function Editor({ village, reload }: { village: VillageDetail; reload: () => void }) {
  const id = village.village.id

  return (
    <>
      <Section
        title={tr.resourcesTitle}
        labels={resources.map(([, label]) => label)}
        initial={resources.map(([key]) => String(Math.floor(Number(village.resources[key]))))}
        reload={reload}
        save={async ([wood, clay, iron]) => setResources(id, { wood, clay, iron })}
      />
      <Section
        title={tr.admin.unitsAtHome}
        labels={unitIds.map((unitId) => tr.unitNames[unitId])}
        initial={unitIds.map((unitId) => String(village.home[unitId - 1] ?? 0))}
        reload={reload}
        save={async (counts) => setUnits(id, counts)}
      />
      <section className="admin-readonly">
        <h4>{tr.admin.troopsOutside}</h4>
        <p>
          <small>{tr.admin.readOnly}</small>
        </p>
        <p>
          {tr.admin.marching}: {army(village.marching)}
        </p>
        {village.abroad.length === 0 ? (
          <p>
            {tr.admin.abroad}: {tr.none}
          </p>
        ) : (
          <ul className="admin-list">
            {village.abroad.map((stay) => (
              <li key={stay.id}>
                <VillageLink village={stay.village} />
                <span>{army(stay.units)}</span>
              </li>
            ))}
          </ul>
        )}
      </section>
      <Section
        title={tr.admin.buildingLevels}
        labels={buildingIds.map((buildingId) => tr.buildingNames[buildingId as keyof typeof tr.buildingNames])}
        initial={buildingIds.map((buildingId) =>
          String(village.buildings.find((b) => Number(b.id) === buildingId)?.level ?? 0),
        )}
        reload={reload}
        save={async (levels, changed) =>
          setBuildings(
            id,
            buildingIds.map((buildingId, i) => ({ id: buildingId, level: levels[i] })).filter((_, i) => changed[i]),
          )
        }
      />
    </>
  )
}

export function VillageCard({ id, name, x, y, points }: { id: string; name: string; x: number; y: number; points: number }) {
  const { data, error, reload } = useLive(() => getVillage(id), `village-card ${id}`)

  return (
    <article className="admin-vcard">
      <header>
        <div>
          <h3>{name}</h3>
          <small>
            {x}|{y} · {points} {tr.points.toLowerCase()}
          </small>
        </div>
        <Link to={`/koyler/${id}`}>{tr.admin.openVillage} →</Link>
      </header>
      {error && <p className="error">{error}</p>}
      {!data && !error && <p>{tr.loading}</p>}
      {data && <Editor village={data} reload={reload} />}
    </article>
  )
}
