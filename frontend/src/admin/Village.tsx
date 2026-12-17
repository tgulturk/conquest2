import { useState } from 'react'
import { useParams } from 'react-router'
import { confirm } from '../confirm'
import { army, resources } from '../format'
import { tr } from '../i18n/tr'
import { finish, getVillage, setResources, setUnits, type VillageDetail } from './api'
import { useCommand, useLive } from './hooks'
import { Link } from 'react-router'
import { Countdown, VillageLink } from './shared'

type Run = (command: () => Promise<void>) => Promise<boolean>

/** Numbers that are read until "change" is pressed. The fields are filled once, so a refresh does not undo typing. */
function Amounts({
  fields,
  busy,
  onSave,
}: {
  fields: { label: string; value: number }[]
  busy: boolean
  onSave: (values: number[]) => Promise<boolean>
}) {
  const [draft, setDraft] = useState<string[]>()

  if (!draft)
    return (
      <>
        <dl className="admin-facts">
          {fields.map((field) => (
            <div key={field.label}>
              <dt>{field.label}</dt>
              <dd>{Math.floor(field.value)}</dd>
            </div>
          ))}
        </dl>
        <button type="button" onClick={() => setDraft(fields.map((f) => String(Math.floor(f.value))))}>
          {tr.admin.change}
        </button>
      </>
    )

  return (
    <form
      onSubmit={async (event) => {
        event.preventDefault()
        if (await onSave(draft.map(Number))) setDraft(undefined)
      }}
    >
      <div className="admin-facts">
        {fields.map((field, i) => (
          <label key={field.label}>
            {field.label}
            <input
              type="number"
              min={0}
              required
              value={draft[i]}
              onChange={(event) => setDraft(draft.map((v, j) => (j === i ? event.target.value : v)))}
            />
          </label>
        ))}
      </div>
      <div className="admin-row">
        <button type="submit" disabled={busy}>
          {tr.save}
        </button>
        <button type="button" onClick={() => setDraft(undefined)}>
          {tr.mailCancel}
        </button>
      </div>
    </form>
  )
}

function Queues({ village, busy, run }: { village: VillageDetail; busy: boolean; run: Run }) {
  const id = village.village.id
  const hurry = (queue: 'construction' | 'training' | 'research', orderId: number | string) => async () => {
    if (await confirm(tr.admin.confirmFinish)) await run(() => finish(id, queue, orderId))
  }
  const button = (queue: 'construction' | 'training' | 'research', orderId: number | string) => (
    <button type="button" disabled={busy} onClick={hurry(queue, orderId)}>
      {tr.admin.finishNow}
    </button>
  )

  return (
    <>
      <h3>{tr.construction}</h3>
      {village.construction.length === 0 && <p>{tr.queueEmpty}</p>}
      <ul className="admin-list">
        {village.construction.map((order) => (
          <li key={order.id}>
            <span>
              {tr.buildingNames[Number(order.buildingId) as keyof typeof tr.buildingNames]} · {tr.level} {order.level}
            </span>
            <Countdown to={order.dueAt} />
            {button('construction', order.id)}
          </li>
        ))}
      </ul>

      <h3>{tr.trainingQueue}</h3>
      {village.training.length === 0 && <p>{tr.trainingEmpty}</p>}
      <ul className="admin-list">
        {village.training.map((order) => (
          <li key={order.id}>
            <span>
              {tr.unitNames[Number(order.unitId) as keyof typeof tr.unitNames]} · {order.remaining} {tr.remaining}
            </span>
            <Countdown to={order.endsAt} />
            {button('training', order.id)}
          </li>
        ))}
      </ul>

      <h3>{tr.researchCost}</h3>
      {village.research.length === 0 && <p>{tr.admin.noResearch}</p>}
      <ul className="admin-list">
        {village.research.map((order) => (
          <li key={order.id}>
            <span>{tr.unitNames[Number(order.unitId) as keyof typeof tr.unitNames]}</span>
            <Countdown to={order.dueAt} />
            {button('research', order.id)}
          </li>
        ))}
      </ul>
    </>
  )
}

export default function VillagePage() {
  const id = useParams().id!
  const { data, error: loadError, reload } = useLive(() => getVillage(id), `village ${id}`)
  const { error, busy, run } = useCommand(reload)

  if (loadError) return <p className="error">{loadError}</p>
  if (!data) return <p>{tr.loading}</p>

  return (
    // Keyed, so that what was being typed for one village is not saved to another.
    <div key={id}>
      <Link className="admin-back" to="/">
        ← {tr.admin.players}
      </Link>
      <header className="admin-head">
        <div>
          <h2>{data.village.name}</h2>
          <p>
            <VillageLink village={data.village} />
          </p>
        </div>
      </header>
      <dl className="admin-facts">
        <div>
          <dt>{tr.points}</dt>
          <dd>{data.points}</dd>
        </div>
        <div>
          <dt>{tr.loyalty}</dt>
          <dd>{data.loyalty}</dd>
        </div>
        <div>
          <dt>{tr.capacity}</dt>
          <dd>{data.capacity}</dd>
        </div>
        <div>
          <dt>{tr.population}</dt>
          <dd>
            {data.population}/{data.populationCapacity}
          </dd>
        </div>
      </dl>
      <p>
        <small>
          {resources
            .map(([key, label]) => `${label} ${Math.floor(Number(data.hourlyProduction[key]))}${tr.perHour}`)
            .join(' · ')}
        </small>
      </p>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}

      <h3>{tr.resourcesTitle}</h3>
      <Amounts
        fields={resources.map(([key, label]) => ({ label, value: Number(data.resources[key]) }))}
        busy={busy}
        onSave={([wood, clay, iron]) => run(() => setResources(id, { wood, clay, iron }))}
      />

      <h3>{tr.troopsAtHome}</h3>
      <Amounts
        fields={data.home.map((count, i) => ({
          label: tr.unitNames[(i + 1) as keyof typeof tr.unitNames],
          value: Number(count),
        }))}
        busy={busy}
        onSave={(units) => run(() => setUnits(id, units))}
      />

      <h3>{tr.admin.troopsElsewhere}</h3>
      <p>
        {tr.admin.inTraining}: {army(data.inTraining)}
      </p>
      <p>
        {tr.admin.marching}: {army(data.marching)}
      </p>

      <h4>{tr.admin.abroad}</h4>
      {data.abroad.length === 0 && <p>{tr.none}</p>}
      <ul className="admin-list">
        {data.abroad.map((stay) => (
          <li key={stay.id}>
            <VillageLink village={stay.village} />
            <span>{army(stay.units)}</span>
          </li>
        ))}
      </ul>

      <h4>{tr.admin.hosting}</h4>
      {data.hosting.length === 0 && <p>{tr.none}</p>}
      <ul className="admin-list">
        {data.hosting.map((stay) => (
          <li key={stay.id}>
            <VillageLink village={stay.village} />
            <span>{army(stay.units)}</span>
          </li>
        ))}
      </ul>

      <h4>{tr.admin.incoming}</h4>
      {data.incoming.length === 0 && <p>{tr.none}</p>}
      <ul className="admin-list">
        {data.incoming.map((march) => (
          <li key={march.id}>
            <span>{tr.admin.kinds[march.kind] ?? march.kind}</span>
            <VillageLink village={march.village} />
            <span>{army(march.units)}</span>
            <Countdown to={march.arrivesAt} />
          </li>
        ))}
      </ul>

      <Queues village={data} busy={busy} run={run} />

      <h3>{tr.buildings}</h3>
      <dl className="admin-facts">
        {data.buildings.map((building) => (
          <div key={building.id}>
            <dt>{tr.buildingNames[Number(building.id) as keyof typeof tr.buildingNames]}</dt>
            <dd>{building.level}</dd>
          </div>
        ))}
      </dl>
    </div>
  )
}
