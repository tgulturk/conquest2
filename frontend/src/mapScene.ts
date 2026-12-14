import { Application, Container, Graphics, GraphicsContext, Text } from 'pixi.js'
import type { MapVillage } from './api/client'

const TILE = 32
const MAX_SCALE = 3
/** A press that moves less than this is a tap, not a drag. */
const TAP_SLOP = 8
/** Below this zoom the houses are drawn larger than their tiles, so that they can still be seen. */
const SMALLEST_HOUSE = 0.6

export const colours = {
  current: '#ffd43b',
  own: '#4dabf7',
  other: '#e8590c',
  bandit: '#adb5bd',
}

function house(colour: string) {
  return new GraphicsContext()
    .poly([4, 15, 16, 5, 28, 15])
    .rect(7, 15, 18, 12)
    .fill(colour)
    .stroke({ width: 1.5, color: '#1b1b1b' })
    .rect(14, 19, 5, 8)
    .fill('#1b1b1b')
}

export interface MapScene {
  show(villages: MapVillage[], size: number, currentId: string): void
  select(tile: { x: number; y: number } | null): void
  zoomBy(factor: number): void
  centreOn(x: number, y: number): void
  destroy(): void
}

/**
 * Draws the map into the host and handles dragging, pinching, the wheel and taps. Renders only when
 * something changed, so an idle map costs nothing.
 */
export async function createMapScene(host: HTMLElement, onTap: (x: number, y: number) => void): Promise<MapScene> {
  const app = new Application()
  await app.init({
    width: host.clientWidth,
    height: host.clientHeight,
    background: '#2b5d34',
    antialias: true,
    autoDensity: true,
    resolution: window.devicePixelRatio,
    autoStart: false,
  })
  host.appendChild(app.canvas)

  const world = new Container()
  const ground = new Graphics()
  const axis = new Container()
  const houses = new Container()
  const selection = new Graphics().rect(0, 0, TILE, TILE).stroke({ width: 3, color: '#ffffff' })
  selection.visible = false
  world.addChild(ground, axis, houses, selection)
  app.stage.addChild(world)

  const contexts = {
    current: house(colours.current),
    own: house(colours.own),
    other: house(colours.other),
    bandit: house(colours.bandit),
  }
  let size = 50
  let drawnSize = 0

  let frame = 0
  const draw = () => {
    frame ||= requestAnimationFrame(() => {
      frame = 0
      app.render()
    })
  }

  const sizeHouses = () => {
    const boost = Math.max(1, SMALLEST_HOUSE / world.scale.x)
    for (const marker of houses.children) marker.scale.set(boost)
  }

  const minScale = () => Math.min(1, Math.min(app.screen.width, app.screen.height) / (size * TILE))

  // The middle of the view never leaves the map.
  const clamp = () => {
    const extent = size * TILE * world.scale.x
    const { width, height } = app.screen
    world.x = Math.min(width / 2, Math.max(width / 2 - extent, world.x))
    world.y = Math.min(height / 2, Math.max(height / 2 - extent, world.y))
    draw()
  }

  /** Zooms keeping the point under (x, y) where it is. */
  const zoomAt = (factor: number, x: number, y: number) => {
    const scale = Math.min(MAX_SCALE, Math.max(minScale(), world.scale.x * factor))
    const ratio = scale / world.scale.x
    world.x = x - (x - world.x) * ratio
    world.y = y - (y - world.y) * ratio
    world.scale.set(scale)
    sizeHouses()
    clamp()
  }

  const at = (event: { clientX: number; clientY: number }) => {
    const bounds = app.canvas.getBoundingClientRect()
    return { x: event.clientX - bounds.left, y: event.clientY - bounds.top }
  }

  const pointers = new Map<number, { x: number; y: number }>()
  let pressed: { x: number; y: number } | null = null

  const down = (event: PointerEvent) => {
    if (event.button !== 0) return
    const point = at(event)
    pointers.set(event.pointerId, point)
    pressed = pointers.size === 1 ? point : null
    // Keeps the drag going when it leaves the map. Fails for a pointer that is already gone.
    try {
      host.setPointerCapture(event.pointerId)
    } catch {
      // The drag then ends at the edge.
    }
  }

  const move = (event: PointerEvent) => {
    const before = pointers.get(event.pointerId)
    if (!before) return
    const point = at(event)
    const other = [...pointers].find(([id]) => id !== event.pointerId)?.[1]
    pointers.set(event.pointerId, point)

    if (pressed && Math.hypot(point.x - pressed.x, point.y - pressed.y) > TAP_SLOP) pressed = null

    if (!other) {
      world.x += point.x - before.x
      world.y += point.y - before.y
      clamp()
      return
    }

    // Two fingers: follow their midpoint and the distance between them.
    world.x += (point.x - before.x) / 2
    world.y += (point.y - before.y) / 2
    const was = Math.hypot(before.x - other.x, before.y - other.y)
    const is = Math.hypot(point.x - other.x, point.y - other.y)
    zoomAt(was > 0 ? is / was : 1, (point.x + other.x) / 2, (point.y + other.y) / 2)
  }

  const up = (event: PointerEvent) => {
    if (!pointers.delete(event.pointerId) || !pressed || event.type !== 'pointerup') return
    pressed = null
    const point = at(event)
    const x = Math.floor((point.x - world.x) / world.scale.x / TILE)
    const y = Math.floor((point.y - world.y) / world.scale.y / TILE)
    if (x >= 0 && y >= 0 && x < size && y < size) onTap(x, y)
  }

  const wheel = (event: WheelEvent) => {
    event.preventDefault()
    const point = at(event)
    zoomAt(Math.exp(-event.deltaY * 0.0015), point.x, point.y)
  }

  host.addEventListener('pointerdown', down)
  host.addEventListener('pointermove', move)
  host.addEventListener('pointerup', up)
  host.addEventListener('pointercancel', up)
  host.addEventListener('wheel', wheel, { passive: false })

  const resize = new ResizeObserver(() => {
    app.renderer.resize(host.clientWidth, host.clientHeight)
    clamp()
  })
  resize.observe(host)

  const drawGround = () => {
    ground.clear()
    ground.rect(0, 0, size * TILE, size * TILE).fill('#4c8c4a')
    for (let x = 0; x < size; x++) {
      for (let y = (x + 1) % 2; y < size; y += 2) ground.rect(x * TILE, y * TILE, TILE, TILE)
    }
    ground.fill('#478445')

    for (const label of axis.removeChildren()) label.destroy()
    for (let i = 0; i < size; i += 5) {
      for (let j = 0; j < size; j += 5) {
        const label = new Text({ text: `${i}|${j}`, style: { fontSize: 8, fill: '#e9ecef' } })
        label.position.set(i * TILE + 2, j * TILE + 1)
        label.alpha = 0.6
        axis.addChild(label)
      }
    }
  }

  return {
    show(villages, mapSize, currentId) {
      size = mapSize
      if (drawnSize !== size) {
        drawGround()
        drawnSize = size
      }

      for (const old of houses.removeChildren()) old.destroy()
      for (const village of villages) {
        const kind =
          village.id === currentId ? 'current' : village.own ? 'own' : village.owner === null ? 'bandit' : 'other'
        const marker = new Graphics(contexts[kind])
        marker.pivot.set(TILE / 2)
        marker.position.set((Number(village.x) + 0.5) * TILE, (Number(village.y) + 0.5) * TILE)
        houses.addChild(marker)
      }
      sizeHouses()
      draw()
    },

    select(tile) {
      selection.visible = tile !== null
      if (tile) selection.position.set(tile.x * TILE, tile.y * TILE)
      draw()
    },

    zoomBy(factor) {
      zoomAt(factor, app.screen.width / 2, app.screen.height / 2)
    },

    centreOn(x, y) {
      world.scale.set(1)
      sizeHouses()
      world.x = app.screen.width / 2 - (x + 0.5) * TILE * world.scale.x
      world.y = app.screen.height / 2 - (y + 0.5) * TILE * world.scale.y
      clamp()
    },

    destroy() {
      cancelAnimationFrame(frame)
      resize.disconnect()
      host.removeEventListener('pointerdown', down)
      host.removeEventListener('pointermove', move)
      host.removeEventListener('pointerup', up)
      host.removeEventListener('pointercancel', up)
      host.removeEventListener('wheel', wheel)
      for (const context of Object.values(contexts)) context.destroy()
      app.destroy({ removeView: true }, { children: true })
    },
  }
}
