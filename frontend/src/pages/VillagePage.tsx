import { useEffect, useState } from 'react'
import { getVillages, type Village } from '../api/client'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'

export default function VillagePage({ onLogout }: { onLogout: () => Promise<void> }) {
  const [villages, setVillages] = useState<Village[]>()
  const [error, setError] = useState('')

  useEffect(() => {
    getVillages().then(setVillages, (caught: unknown) => setError(errorText(caught)))
  }, [])

  return (
    <main>
      <header>
        <h1>{tr.title}</h1>
        <button type="button" onClick={() => onLogout().catch((caught: unknown) => setError(errorText(caught)))}>
          {tr.logout}
        </button>
      </header>
      {error && <p className="error" role="alert">{error}</p>}
      {!villages && !error && <p>{tr.loading}</p>}
      {villages?.map((village) => (
        <section key={village.id}>
          <h2>{village.name}</h2>
          <p>
            {tr.coordinates}: {village.x}|{village.y} · {tr.points}: {village.points} · {tr.loyalty}: {village.loyalty}
          </p>
          <dl className="resources">
            {([[tr.wood, village.wood], [tr.clay, village.clay], [tr.iron, village.iron], [tr.capacity, village.capacity]] as const).map(
              ([label, amount]) => (
                <div key={label}>
                  <dt>{label}</dt>
                  <dd>{amount}</dd>
                </div>
              ),
            )}
          </dl>
          <h3>{tr.buildings}</h3>
          <table>
            <tbody>
              {village.buildings.map((building) => (
                <tr key={building.id}>
                  <th scope="row">{tr.buildingNames[Number(building.id)]}</th>
                  <td>
                    {tr.level} {building.level}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </section>
      ))}
    </main>
  )
}
