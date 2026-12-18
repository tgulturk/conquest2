import { MAP_CELLS } from './mapTiles'

export interface Target {
  x: number
  y: number
}

interface Props {
  x: string
  y: string
  onX: (value: string) => void
  onY: (value: string) => void
}

export default function TargetFields({ x, y, onX, onY }: Props) {
  return (
    <div className="target">
      <label>
        X
        <input type="number" min="0" max={MAP_CELLS - 1} required value={x} onChange={(e) => onX(e.target.value)} />
      </label>
      <label>
        Y
        <input type="number" min="0" max={MAP_CELLS - 1} required value={y} onChange={(e) => onY(e.target.value)} />
      </label>
    </div>
  )
}
