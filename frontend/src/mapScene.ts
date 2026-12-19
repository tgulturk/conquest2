import { Application, Assets, Container, Graphics, Rectangle, Sprite, Text, Texture } from 'pixi.js'
import type { MapVillage } from './api/client'
import { MAP_PIXELS, slotAt, slotNear, tierOf } from './mapTiles'
import { pictureSrc } from './quality'

const MAX_SCALE = 2.5
const START_SCALE = 0.55
/** A press that moves less than this is a tap, not a drag. */
const TAP_SLOP = 8
/** How long a finger rests on a village before its tooltip shows, in milliseconds. */
const HOLD_MS = 450
/** The strip along the top and the left edge that carries the coordinates. */
const AXIS = 22
/** A village picture is this many cells wide; its meadow fades out, so it blends into the map. */
// 1: the first 50x50 picture. 2: the 4096 px picture of four generated quadrants.
const MAP_PICTURE_VERSION = 2
const VILLAGE_CELLS = 4.5
/**
 * The obelisk is a sheet of animation frames, drawn one after another. Its frames sit in a grid, each with a margin
 * of transparent pixels, given here as a share of the width of a cell.
 */
const OBELISK_CELLS = VILLAGE_CELLS
const OBELISK_COLUMNS = 6
const OBELISK_ROWS = 5
const OBELISK_FRAMES = 30
const OBELISK_MARGIN = 13 / 472
const OBELISK_FRAME_MS = 100
/** The sheet keeps its name between versions and the browser holds it for a day: bump this when it changes. */
const OBELISK_VERSION = 4
/** How close to a clearing a tap must land to pick it, in cells. */
const TAP_REACH = 1.1

/** The gold of the glow, the same as the highlight of the buildings in the village. */
const GLOW = 0xf2c14e

/** How a village relates to the player; each has its own soft glow on the map. */
export type Relation = 'active' | 'own' | 'clan' | 'ally' | 'enemy' | 'bandit' | 'other'

export const RELATION_COLORS: Record<Relation, number | null> = {
  active: 0xffffff,
  own: 0xf2c14e,
  clan: 0x1b2f8a,
  ally: 0x2ec4c6,
  enemy: 0xff2800,
  bandit: null,
  other: null,
}

/** The resting glow is much fainter than the gold one under the mouse. */
const AURA_ALPHA = 0.1

/** How a village relates to the player. The server works out the clan relations. */
export function relationOf(village: MapVillage, activeId: string | undefined): Relation {
  if (village.id === activeId) return 'active'
  if (village.own) return 'own'
  if (village.owner === null) return 'bandit'
  switch (village.relation) {
    case 'Clan':
      return 'clan'
    case 'Ally':
      return 'ally'
    case 'Enemy':
      return 'enemy'
    default:
      return 'other'
  }
}

export interface MapScene {
  setActive(id: string | undefined): void
  show(villages: MapVillage[], size: number): void
  select(tile: { x: number; y: number } | null): void
  zoomBy(factor: number): void
  centreOn(x: number, y: number): void
  destroy(): void
}

/**
 * Draws the map picture with the villages standing on its clearings, and handles dragging, pinching, the
 * wheel and taps. It draws only when something changed, so an idle map costs nothing.
 */
export async function createMapScene(
  host: HTMLElement,
  onTap: (tile: { x: number; y: number } | null) => void,
  /** The village under the mouse, with where the mouse is on the screen; null when there is none. */
  onHover: (village: MapVillage | null, x: number, y: number) => void = () => {},
): Promise<MapScene> {
  const app = new Application()
  await app.init({
    width: host.clientWidth,
    height: host.clientHeight,
    background: '#1f3a22',
    antialias: true,
    autoDensity: true,
    resolution: window.devicePixelRatio,
    autoStart: false,
  })
  host.appendChild(app.canvas)

  const load = async (url: string) => {
    const texture = await Assets.load<Texture>(url)
    texture.source.autoGenerateMipmaps = true
    texture.source.scaleMode = 'linear'
    return texture
  }
  const [ground, obeliskSheet, ...villageTextures] = await Promise.all([
    // The picture keeps its name between versions and the browser holds it for a day: bump this when it changes.
    load(`${pictureSrc('/map/world.webp')}?v=${MAP_PICTURE_VERSION}`),
    load(`${pictureSrc('/map/obelisk.webp')}?v=${OBELISK_VERSION}`),
    ...[1, 2, 3, 4].map((tier) => load(pictureSrc(`/map/village_t${tier}.webp`))),
  ])

  /** The frames of the obelisk are cut out of its sheet once; each cell has a margin of transparent pixels around it. */
  const obeliskFrames: Texture[] = []
  {
    const cellWidth = obeliskSheet.width / OBELISK_COLUMNS
    const cellHeight = obeliskSheet.height / OBELISK_ROWS
    const margin = cellWidth * OBELISK_MARGIN
    for (let i = 0; i < OBELISK_FRAMES; i++) {
      const frame = new Rectangle(
        (i % OBELISK_COLUMNS) * cellWidth + margin,
        Math.floor(i / OBELISK_COLUMNS) * cellHeight + margin,
        cellWidth - 2 * margin,
        cellHeight - 2 * margin,
      )
      obeliskFrames.push(new Texture({ source: obeliskSheet.source, frame }))
    }
  }

  const world = new Container()
  const background = new Sprite(ground)
  background.width = MAP_PIXELS
  background.height = MAP_PIXELS
  const auras = new Container()
  const glows = new Container()
  const places = new Container()
  const shines = new Container()
  world.addChild(background, auras, glows, places, shines)
  const axes = new Container()
  const axisBack = new Graphics()
  axes.addChild(axisBack)
  app.stage.addChild(world, axes)

  const labels: Text[] = []
  const label = (index: number) => {
    let text = labels[index]
    if (!text) {
      text = new Text({ text: '', style: { fontSize: 11, fill: '#f1e9d2', fontFamily: 'sans-serif' } })
      text.anchor.set(0.5)
      axes.addChild(text)
      labels[index] = text
    }
    text.visible = true
    return text
  }

  let size = 20
  let cell = MAP_PIXELS / size
  let villages: { village: MapVillage; px: number; py: number; sprite: Sprite; display: Container }[] = []
  let selected: { x: number; y: number } | null = null
  let hovered: string | null = null
  let activeId: string | undefined
  /** The obelisk shows one frame after the other, on a clock of its own that runs only while it is on the map. */
  let obelisk: Sprite | null = null
  let animation = 0
  let lastFrameAt = 0
  const animate = (now: number) => {
    // Nothing to animate any more: the clock stops until an obelisk is shown again.
    if (!obelisk) {
      animation = 0
      return
    }
    animation = requestAnimationFrame(animate)
    if (now - lastFrameAt < OBELISK_FRAME_MS) return
    lastFrameAt = now
    obelisk.texture = obeliskFrames[Math.floor(now / OBELISK_FRAME_MS) % OBELISK_FRAMES]
    draw()
  }
  const startAnimation = () => {
    if (animation || !obelisk) return
    animation = requestAnimationFrame(animate)
  }

  /** The obelisk: a sprite that shows one frame of its sheet at a time. */
  const placeObelisk = (village: MapVillage, px: number, py: number) => {
    const sprite = new Sprite(obeliskFrames[0])
    sprite.anchor.set(0.5)
    sprite.width = cell * OBELISK_CELLS
    sprite.height = (sprite.width * obeliskFrames[0].height) / obeliskFrames[0].width
    sprite.position.set(px, py)
    obelisk = sprite
    return { village, px, py, sprite, display: sprite as Container }
  }

  /** The faint resting glow under every village, coloured by how it relates to the player. */
  const paintAuras = () => {
    auras.removeChildren().forEach((child) => child.destroy())
    for (const { village, px, py, sprite } of villages) {
      const color = RELATION_COLORS[relationOf(village, activeId)]
      if (color === null) continue
      const halo = new Graphics()
      const radius = sprite.width * 0.4
      const steps = 8
      for (let step = 0; step < steps; step++) {
        halo.circle(0, 0, radius * (0.85 + (0.5 * step) / steps)).fill({ color, alpha: AURA_ALPHA })
      }
      halo.position.set(px, py)
      auras.addChild(halo)
    }
    draw()
  }

  const extent = () => MAP_PIXELS * world.scale.x
  /** The smallest zoom: the picture still covers the whole view, so there is never empty ground to see. */
  const minScale = () => Math.max(app.screen.width, app.screen.height) / MAP_PIXELS

  /** Where a cell is drawn: on its clearing, or in its middle when it has none. */
  const placeOf = (x: number, y: number) => {
    const slot = slotAt(x, y)
    return slot ? { px: slot.px, py: slot.py } : { px: (x + 0.5) * cell, py: (y + 0.5) * cell }
  }

  /**
   * The villages under the mouse or picked glow gold and get brighter, like the buildings of a village do.
   * No filters: a soft gold disc is stacked from a few see-through circles under the village, and a
   * lighter copy of the village is added on top of it.
   */
  const highlight = () => {
    glows.removeChildren().forEach((child) => child.destroy())
    shines.removeChildren().forEach((child) => child.destroy())
    for (const { village, px, py, sprite } of villages) {
      const on = village.id === hovered || (selected?.x === Number(village.x) && selected?.y === Number(village.y))
      if (!on) continue
      const halo = new Graphics()
      const radius = sprite.width * 0.4
      const steps = 10
      for (let step = 0; step < steps; step++) {
        halo.circle(0, 0, radius * (0.85 + (0.5 * step) / steps)).fill({ color: GLOW, alpha: 0.16 })
      }
      halo.position.set(px, py)
      glows.addChild(halo)

      const shine = new Sprite(sprite.texture)
      shine.anchor.set(0.5)
      shine.width = sprite.width
      shine.height = sprite.height
      shine.position.set(px, py)
      shine.blendMode = 'add'
      shine.alpha = 0.22
      shines.addChild(shine)
    }
    draw()
  }

  const render = () => {
    const scale = world.scale.x
    const { width, height } = app.screen

    // The coordinate strips stay on the screen edges.
    axisBack.clear()
    axisBack.rect(0, 0, width, AXIS).fill({ color: '#1b1b1b', alpha: 0.75 })
    axisBack.rect(0, 0, AXIS, height).fill({ color: '#1b1b1b', alpha: 0.75 })
    const step = Math.max(1, Math.ceil(30 / (cell * scale)))
    let shown = 0
    for (let x = 0; x < size; x += step) {
      const px = world.x + (x + 0.5) * cell * scale
      if (px < AXIS || px > width) continue
      const text = label(shown++)
      text.text = String(x)
      text.position.set(px, AXIS / 2)
    }
    for (let y = 0; y < size; y += step) {
      const py = world.y + (y + 0.5) * cell * scale
      if (py < AXIS || py > height) continue
      const text = label(shown++)
      text.text = String(y)
      text.position.set(AXIS / 2, py)
    }
    for (let i = shown; i < labels.length; i++) labels[i].visible = false

    app.render()
  }

  let frame = 0
  const draw = () => {
    frame ||= requestAnimationFrame(() => {
      frame = 0
      render()
    })
  }

  // The picture always fills the view when it is bigger than it, and sits in the middle when it is smaller.
  const clamp = () => {
    const { width, height } = app.screen
    const fit = (view: number, position: number) =>
      extent() <= view ? (view - extent()) / 2 : Math.min(0, Math.max(view - extent(), position))
    world.x = fit(width, world.x)
    world.y = fit(height, world.y)
    draw()
  }

  /** Zooms keeping the point under (x, y) where it is. */
  const zoomAt = (factor: number, x: number, y: number) => {
    const scale = Math.min(MAX_SCALE, Math.max(minScale(), world.scale.x * factor))
    const ratio = scale / world.scale.x
    world.x = x - (x - world.x) * ratio
    world.y = y - (y - world.y) * ratio
    world.scale.set(scale)
    clamp()
  }

  const at = (event: { clientX: number; clientY: number }) => {
    const bounds = app.canvas.getBoundingClientRect()
    return { x: event.clientX - bounds.left, y: event.clientY - bounds.top }
  }

  const pointers = new Map<number, { x: number; y: number }>()
  let pressed: { x: number; y: number } | null = null
  // A finger has no hover, so holding it on a village stands in for one.
  let hold = 0
  let held = false
  const cancelHold = () => {
    window.clearTimeout(hold)
    hold = 0
  }

  const down = (event: PointerEvent) => {
    if (event.button !== 0) return
    const point = at(event)
    pointers.set(event.pointerId, point)
    pressed = pointers.size === 1 ? point : null
    cancelHold()
    if (event.pointerType !== 'mouse') {
      // The tooltip of the last hold stays until the map is touched again.
      held = false
      leave()
      if (pressed)
        hold = window.setTimeout(() => {
          hover(event)
          held = hovered !== null
          if (held) pressed = null
        }, HOLD_MS)
    }
    // Keeps the drag going when it leaves the map. Fails for a pointer that is already gone.
    try {
      host.setPointerCapture(event.pointerId)
    } catch {
      // The drag then ends at the edge.
    }
  }

  const hover = (event: PointerEvent) => {
    const point = at(event)
    const slot = slotNear((point.x - world.x) / world.scale.x, (point.y - world.y) / world.scale.x, cell * TAP_REACH)
    const found = slot && villages.find(({ village }) => Number(village.x) === slot.x && Number(village.y) === slot.y)
    const id = found ? found.village.id : null
    host.style.cursor = found ? 'pointer' : ''
    if (id !== hovered) {
      hovered = id
      highlight()
    }
    onHover(found ? found.village : null, event.clientX, event.clientY)
  }

  const out = (event: PointerEvent) => {
    // A finger leaves as soon as it is lifted, which must not take its tooltip away.
    if (event.pointerType === 'mouse') leave()
  }

  const leave = () => {
    host.style.cursor = ''
    if (hovered !== null) {
      hovered = null
      highlight()
    }
    onHover(null, 0, 0)
  }

  const move = (event: PointerEvent) => {
    const before = pointers.get(event.pointerId)
    if (!before) {
      if (event.pointerType === 'mouse' && pointers.size === 0) hover(event)
      return
    }
    const point = at(event)
    // A resting finger is never quite still.
    if ((pressed || held) && event.pointerType !== 'mouse') {
      const from = pressed ?? before
      if (Math.hypot(point.x - from.x, point.y - from.y) <= TAP_SLOP) return
    }
    cancelHold()
    held = false
    // Dragging the map, so no tooltip.
    onHover(null, 0, 0)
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
    cancelHold()
    if (!pointers.delete(event.pointerId) || !pressed || event.type !== 'pointerup') return
    pressed = null
    const point = at(event)
    const px = (point.x - world.x) / world.scale.x
    const py = (point.y - world.y) / world.scale.x
    const slot = slotNear(px, py, cell * TAP_REACH)
    // An empty clearing is told too: the map decides whether it has anything to offer there.
    onTap(slot ? { x: slot.x, y: slot.y } : null)
  }

  const wheel = (event: WheelEvent) => {
    event.preventDefault()
    const point = at(event)
    zoomAt(Math.exp(-event.deltaY * 0.0015), point.x, point.y)
  }

  // A long press would otherwise open the browser's own menu.
  const noMenu = (event: Event) => event.preventDefault()

  host.addEventListener('pointerdown', down)
  host.addEventListener('pointermove', move)
  host.addEventListener('pointerup', up)
  host.addEventListener('pointercancel', up)
  host.addEventListener('pointerleave', out)
  host.addEventListener('contextmenu', noMenu)
  host.addEventListener('wheel', wheel, { passive: false })

  const resize = new ResizeObserver(() => {
    app.renderer.resize(host.clientWidth, host.clientHeight)
    world.scale.set(Math.max(world.scale.x, minScale()))
    clamp()
  })
  resize.observe(host)

  world.scale.set(Math.max(START_SCALE, minScale()))

  return {
    show(list, mapSize) {
      size = mapSize
      cell = MAP_PIXELS / size
      places.removeChildren().forEach((child) => child.destroy())
      obelisk = null
      villages = list.map((village) => {
        const { px, py } = placeOf(Number(village.x), Number(village.y))
        if (village.obelisk) return placeObelisk(village, px, py)
        const sprite = new Sprite(villageTextures[tierOf(Number(village.points)) - 1])
        sprite.anchor.set(0.5)
        sprite.width = sprite.height = cell * VILLAGE_CELLS
        sprite.position.set(px, py)
        // A bandit village is the same picture under a grey filter.
        if (village.owner === null) sprite.tint = 0x8c8c8c
        return { village, px, py, sprite, display: sprite }
      })
      // Lower villages are drawn over the ones above them, as they would overlap on the ground.
      for (const { display } of [...villages].sort((a, b) => a.py - b.py)) places.addChild(display)
      hovered = null
      paintAuras()
      highlight()
      clamp()
      startAnimation()
    },

    setActive(id) {
      activeId = id
      paintAuras()
    },

    select(tile) {
      selected = tile
      highlight()
    },

    zoomBy(factor) {
      zoomAt(factor, app.screen.width / 2, app.screen.height / 2)
    },

    centreOn(x, y) {
      const { px, py } = placeOf(x, y)
      const scale = Math.max(START_SCALE, minScale())
      world.scale.set(scale)
      world.x = app.screen.width / 2 - px * scale
      world.y = app.screen.height / 2 - py * scale
      clamp()
    },

    destroy() {
      cancelAnimationFrame(frame)
      cancelAnimationFrame(animation)
      resize.disconnect()
      host.removeEventListener('pointerdown', down)
      host.removeEventListener('pointermove', move)
      host.removeEventListener('pointerup', up)
      host.removeEventListener('pointercancel', up)
      cancelHold()
      host.removeEventListener('pointerleave', out)
      host.removeEventListener('contextmenu', noMenu)
      host.removeEventListener('wheel', wheel)
      // The textures stay in the Assets cache: a map opened again, or a second one mounting while this one goes, shares them.
      app.destroy({ removeView: true }, { children: true })
    },
  }
}
