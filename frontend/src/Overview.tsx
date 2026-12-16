import { Link } from 'react-router'
import type { Village } from './api/client'
import { resources, stockAt } from './format'
import { tr } from './i18n/tr'

export default function Overview({ villages, elapsed }: { villages: Village[]; elapsed: number }) {
  return (
    <section>
      <div className="scroll">
        <table className="overview">
          <thead>
            <tr>
              <th>{tr.village}</th>
              <th>{tr.points}</th>
              {resources.map(([key, label]) => (
                <th key={key} title={label}>
                  <img className="overview-icon" src={`/assets/hud/icon-${key}.webp`} alt={label} />
                </th>
              ))}
              <th title={tr.capacity}>
                <img className="overview-icon" src="/assets/hud/icon-storage.webp" alt={tr.capacity} />
              </th>
              <th title={tr.population}>
                <img className="overview-icon" src="/assets/hud/icon-population.webp" alt={tr.population} />
              </th>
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
