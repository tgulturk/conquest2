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
    layer: { src: '/assets/scene/headquarters.png', box: [38.02, 27.58, 17.89, 28.7] },
    smoke: [[42.04, 32.99], [50.62, 27.74]],
  },
  2: {
    hit: [5.82, 12.42, 17.47, 20.01],
    layer: { src: '/assets/scene/woodcutter.png', box: [5.36, 12.04, 22.69, 26.79] },
  },
  3: {
    hit: [5.43, 67.29, 23.29, 27.26],
    layer: { src: '/assets/scene/clay-pit.png', box: [2.9, 57.8, 26.23, 40.21] },
  },
  4: {
    hit: [79.97, 9.32, 13.98, 18.98],
    layer: { src: '/assets/scene/iron-mine.png', box: [79.87, 8.2, 19.79, 25.33] },
  },
  5: {
    hit: [80.75, 53.49, 15.14, 29.33],
    layer: { src: '/assets/scene/farm.png', box: [80.54, 53.24, 19.46, 36.18] },
  },
  6: {
    hit: [64.44, 43.48, 18.83, 22.08],
    layer: { src: '/assets/scene/rally-point.png', box: [64.51, 43.32, 18.38, 22.16] },
  },
  7: {
    hit: [55.12, 65.56, 12.81, 15.53],
    layer: { src: '/assets/scene/warehouse.png', box: [55.02, 65.21, 13.17, 16.27] },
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
    hit: [38.82, 76.6, 10.09, 13.8],
  },
  12: {
    hit: [32.8, 61.77, 14.36, 18.63],
    layer: { src: '/assets/scene/market.png', box: [32.78, 61.24, 14.4, 19.51] },
  },
  13: {
    hit: [56.09, 16.91, 23.68, 29.33],
    layer: { src: '/assets/scene/palace.png', box: [55.95, 19.97, 23.96, 26.32] },
  },
  14: {
    hit: [48.99, 15.6, 11.65, 15.67],
    layer: { src: '/assets/scene/workshop.png', box: [48.99, 15.6, 11.65, 15.67] },
  },
  15: {
    hit: [90.84, 42.1, 7.57, 9.66],
    layer: { src: '/assets/scene/hidden-stash.png', box: [90.44, 41.73, 8.0, 9.72] },
  },
}

/** The whole wall at each stage (fence, palisade, stone wall), as a picture that lines up with the background. */
export const wallLayers: { src: string; box: Box }[] = [
  { src: '/assets/scene/wall-1.png', box: [15.33, 14.68, 72.77, 75.99] },
  { src: '/assets/scene/wall-2.png', box: [14.47, 12.3, 73.62, 78.37] },
  { src: '/assets/scene/wall-3.png', box: [10.57, 8.73, 77.05, 83.2] },
]

/** Things in the village that are not buildings: the notice board (rankings), the mailbox (messages), the meeting platform (clan). */
export const extras: Record<'board' | 'post' | 'clan', Spot> = {
  board: {
    hit: [44.45, 50.03, 3.88, 6.56],
    layer: { src: '/assets/scene/notice-board.png', box: [44.64, 50.2, 3.5, 6.08] },
  },
  post: {
    hit: [53.57, 40.44, 2.91, 8.9],
    layer: { src: '/assets/scene/post.png', box: [53.77, 40.44, 2.72, 8.63] },
  },
  clan: {
    hit: [51.82, 55.21, 9.7, 11.39],
    layer: { src: '/assets/scene/community.png', box: [51.82, 55.03, 9.71, 11.57] },
  },
}
