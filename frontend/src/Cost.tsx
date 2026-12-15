import Asset from './Asset'
import { resourcePictures } from './assets'
import { duration, resources } from './format'
import { resourceIcons } from './icons'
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
          <Asset picture={resourcePictures[key]}>{resourceIcons[key]}</Asset>
          <span className="sr-only">{label} </span>
          {Math.floor(Number(cost[key]))}
        </span>
      ))}
      {population !== undefined && (
        <span title={tr.population}>
          <Asset picture={resourcePictures.population}>{resourceIcons.population}</Asset>
          <span className="sr-only">{tr.population} </span>
          {population}
        </span>
      )}
      <time>{duration(Number(seconds))}</time>
    </span>
  )
}
