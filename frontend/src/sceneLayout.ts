// Where everything stands on the village picture, in percent of it: [left, top, width, height].
// The layers are cut from a picture of the full village that lines up with the background.

export type Box = [number, number, number, number]

export interface Spot {
  /** The part that takes clicks. */
  hit: Box
  /** The building as it looks in the village. Without one the background already shows it. */
  layer?: { src: string; box: Box }
  /** Chimneys that smoke once built: [left, top]. */
  smoke?: [number, number][]
}

/** By building number. */
export const spots: Record<number, Spot> = {
  1: {
    hit: [38.82, 29.68, 15.14, 23.46],
    layer: { src: '/assets/scene/headquarters.png', box: [38.02, 27.58, 17.34, 28.7] },
    smoke: [[42.04, 32.99], [50.62, 27.74]],
  },
  2: {
    hit: [5.82, 12.42, 17.47, 20.01],
    layer: { src: '/assets/scene/woodcutter.png', box: [5.39, 12.04, 22.66, 26.79] },
  },
  3: {
    hit: [5.43, 67.29, 23.29, 27.26],
    layer: { src: '/assets/scene/clay-pit.png', box: [2.9, 57.87, 26.04, 37.76] },
  },
  4: {
    hit: [79.97, 9.32, 13.98, 18.98],
    layer: { src: '/assets/scene/iron-mine.png', box: [82.07, 20.11, 6.32, 8.6] },
  },
  5: {
    hit: [80.75, 53.49, 15.14, 29.33],
    layer: { src: '/assets/scene/farm.png', box: [80.54, 53.24, 19.46, 36.18] },
  },
  6: {
    hit: [51.82, 55.21, 9.7, 11.39],
    layer: { src: '/assets/scene/rally-point.png', box: [51.82, 55.42, 9.71, 11.18] },
  },
  7: {
    hit: [55.12, 65.56, 12.81, 15.53],
    layer: { src: '/assets/scene/warehouse.png', box: [55.02, 65.21, 13.32, 16.27] },
  },
  8: {
    hit: [35.13, 16.91, 11.26, 12.77],
    layer: { src: '/assets/scene/barracks.png', box: [34.93, 16.2, 14.58, 18.32] },
  },
  9: {
    hit: [19.8, 28.99, 15.33, 18.63],
    layer: { src: '/assets/scene/stable.png', box: [19.57, 28.64, 15.77, 19.51] },
  },
  10: {
    hit: [24.26, 47.62, 11.45, 13.8],
    layer: { src: '/assets/scene/smithy.png', box: [24.03, 47.62, 13.24, 18.98] },
    smoke: [[27.72, 49.14]],
  },
  11: {
    hit: [39.01, 79.37, 5.63, 10.01],
    layer: { src: '/assets/scene/wall.png', box: [15.03, 7.01, 72.14, 82.74] },
  },
  12: {
    hit: [32.8, 61.77, 14.36, 18.63],
    layer: { src: '/assets/scene/market.png', box: [32.78, 61.24, 14.4, 19.51] },
  },
  13: {
    hit: [56.09, 16.91, 23.68, 29.33],
    layer: { src: '/assets/scene/palace.png', box: [55.95, 16.53, 23.96, 29.76] },
  },
  14: {
    hit: [8.35, 44.17, 6.6, 9.66],
  },
  15: {
    hit: [91.23, 43.13, 6.21, 7.59],
  },
}
