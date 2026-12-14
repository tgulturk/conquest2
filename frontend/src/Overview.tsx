import { Link } from 'react-router'
import type { Village } from './api/client'
import { resources, stockAt } from './format'
import { tr } from './i18n/tr'

export default function Overview({ villages, elapsed }: { villages: Village[]; elapsed: number }) {
  return (
    <section>
      <h2>{tr.overview}</h2>
      <div className="scroll">
        <table>
          <thead>
            <tr>
              <th>{tr.village}</th>
              <th>{tr.points}</th>
              {resources.map(([key, label]) => (
                <th key={key}>{label}</th>
              ))}
              <th>{tr.capacity}</th>
              <th>{tr.population}</th>
              <th>{tr.loyalty}</th>
            </tr>
          </thead>
          <tbody>
            {villages.map((village) => (
              <tr key={village.id}>
                <td>
                  <Link to={`/?koy=${village.id}`}>
                    {village.name} ({village.x}|{village.y})
                  </Link>
                </td>
                <td>{village.points}</td>
                {resources.map(([key]) => (
                  <td key={key}>{stockAt(village, key, elapsed)}</td>
                ))}
                <td>{village.capacity}</td>
                <td>
                  {village.population}/{village.populationCapacity}
                </td>
                <td>{village.loyalty}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}
