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
    layer: { src: '/assets/scene/headquarters.webp', box: [38.02, 27.58, 17.89, 28.7] },
    smoke: [[42.04, 32.99], [50.62, 27.74]],
  },
  2: {
    hit: [5.82, 12.42, 17.47, 20.01],
    layer: { src: '/assets/scene/woodcutter.webp', box: [5.36, 12.04, 22.69, 26.79] },
  },
  3: {
    hit: [5.43, 67.29, 23.29, 27.26],
    layer: { src: '/assets/scene/clay-pit.webp', box: [2.9, 57.8, 26.23, 40.21] },
  },
  4: {
    hit: [79.97, 9.32, 13.98, 18.98],
    layer: { src: '/assets/scene/iron-mine.webp', box: [79.87, 8.2, 19.79, 25.33] },
  },
  5: {
    hit: [77.64, 53.49, 22.36, 46.51],
    layer: { src: '/assets/scene/farm.webp', box: [63.65, 53.24, 36.35, 46.76] },
  },
  6: {
    hit: [63.66, 38.65, 16.69, 20.98],
    layer: { src: '/assets/scene/rally-point.webp', box: [63.66, 38.65, 16.69, 20.98] },
  },
  7: {
    hit: [53.18, 62.8, 12.81, 15.53],
    layer: { src: '/assets/scene/warehouse.webp', box: [53.08, 62.45, 13.17, 16.27] },
  },
  8: {
    hit: [35.13, 16.91, 11.26, 12.77],
    layer: { src: '/assets/scene/barracks.webp', box: [34.93, 16.2, 14.58, 18.32] },
  },
  9: {
    hit: [19.8, 28.99, 15.33, 18.63],
    layer: { src: '/assets/scene/stable.webp', box: [19.57, 28.64, 15.77, 19.51] },
  },
  10: {
    hit: [25.43, 46.79, 11.45, 13.8],
    layer: { src: '/assets/scene/smithy.webp', box: [23.45, 46.79, 14.99, 18.98] },
    smoke: [[27.72, 49.14]],
  },
  11: {
    hit: [38.82, 76.6, 10.09, 13.8],
  },
  12: {
    hit: [32.8, 61.77, 14.36, 18.63],
    layer: { src: '/assets/scene/market.webp', box: [35.12, 61.24, 12.05, 13.29] },
  },
  13: {
    hit: [56.09, 16.91, 23.68, 29.33],
    layer: { src: '/assets/scene/palace.webp', box: [55.95, 19.97, 23.96, 26.32] },
  },
  14: {
    hit: [48.99, 15.6, 11.65, 15.67],
    layer: { src: '/assets/scene/workshop.webp', box: [48.99, 15.6, 11.65, 15.67] },
  },
  15: {
    hit: [90.84, 42.1, 7.57, 9.66],
    layer: { src: '/assets/scene/hidden-stash.webp', box: [90.44, 41.73, 8.0, 9.72] },
  },
}

/** The whole wall at each stage (fence, palisade, stone wall), as a picture that lines up with the background. */
export const wallLayers: { src: string; box: Box }[] = [
  { src: '/assets/scene/wall-1.webp', box: [15.33, 14.68, 72.77, 75.99] },
  { src: '/assets/scene/wall-2.webp', box: [14.47, 12.3, 73.62, 78.37] },
  { src: '/assets/scene/wall-3.webp', box: [10.57, 8.73, 77.05, 83.2] },
]

/** Things in the village that are not buildings: the notice board (rankings), the mailbox (messages), the meeting platform (clan). */
export const extras: Record<'board' | 'post' | 'clan', Spot> = {
  board: {
    hit: [44.45, 50.03, 3.88, 6.56],
    layer: { src: '/assets/scene/notice-board.webp', box: [44.64, 50.2, 3.5, 6.08] },
  },
  post: {
    hit: [53.57, 40.44, 2.91, 8.9],
    layer: { src: '/assets/scene/post.webp', box: [53.77, 40.44, 2.72, 8.63] },
  },
  clan: {
    hit: [50.08, 53.49, 9.7, 11.39],
    layer: { src: '/assets/scene/community.webp', box: [50.08, 53.3, 9.71, 11.57] },
  },
}
