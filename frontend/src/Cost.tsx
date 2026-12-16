import { duration, resources } from './format'
import { tr } from './i18n/tr'

interface Props {
  cost: Record<(typeof resources)[number][0], number | string>
  seconds: number | string
  population?: number | string
  /** What is in the warehouse now; a price above it is marked. */
  stock?: (key: (typeof resources)[number][0]) => number
}

/** A price as small chips: each resource, the population if any, and the time it takes. */
export default function Cost({ cost, seconds, population, stock }: Props) {
  return (
    <span className="cost">
      {resources.map(([key, label]) => (
        <span key={key} title={label} className={stock && stock(key) < Number(cost[key]) ? 'short' : undefined}>
          <img className="cost-icon" src={`/assets/hud/icon-${key}.webp`} alt="" />
          <span className="sr-only">{label} </span>
          {Math.floor(Number(cost[key]))}
        </span>
      ))}
      {population !== undefined && (
        <span title={tr.population}>
          <img className="cost-icon" src="/assets/hud/icon-population.webp" alt="" />
          <span className="sr-only">{tr.population} </span>
          {population}
        </span>
      )}
      <span title={tr.duration}>
        <svg className="cost-clock" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <circle cx="12" cy="12" r="9" />
          <path d="M12 7v5l3 2" />
        </svg>
        <time>{duration(Number(seconds))}</time>
      </span>
    </span>
  )
}
