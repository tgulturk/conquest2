// Every picture the interface asks for. The files go under public/assets; until one is there a
// placeholder shows its name and size. Prompts for making them are in docs/GORSEL-ISTEMLERI.md.

export interface Picture {
  src: string
  size: string
}

const picture = (path: string, size: string): Picture => ({ src: `/assets/${path}`, size })

const building = (name: string) => picture(`buildings/${name}.png`, '512×512')
const resource = (name: string) => picture(`resources/${name}.png`, '256×256')
const unit = (name: string) => picture(`units/${name}.png`, '384×480')
const nav = (name: string) => picture(`ui/nav-${name}.png`, '128×128')

/** The same village with no wall, a fence, a palisade and a stone wall. */
export const villageBackgrounds = [0, 1, 2, 3].map((stage) => picture(`bg/village-${stage}.jpg`, '1920×1080'))

/** Which of those a wall of this level gets. */
export const wallStage = (level: number) => (level === 0 ? 0 : level <= 5 ? 1 : level <= 12 ? 2 : 3)

/** By building number. */
export const buildingPictures: Record<number, Picture> = {
  1: building('headquarters'),
  2: building('woodcutter'),
  3: building('clay-pit'),
  4: building('iron-mine'),
  5: building('farm'),
  6: building('rally-point'),
  7: building('warehouse'),
  8: building('barracks'),
  9: building('stable'),
  10: building('smithy'),
  11: building('wall'),
  12: building('market'),
  13: building('palace'),
  14: building('workshop'),
  15: building('hidden-stash'),
}

export const resourcePictures = {
  wood: resource('wood'),
  clay: resource('clay'),
  iron: resource('iron'),
  capacity: resource('storage'),
  population: resource('population'),
}

/** By unit number. */
export const unitPictures: Record<number, Picture> = {
  1: unit('spearman'),
  2: unit('swordsman'),
  3: unit('axeman'),
  4: unit('scout'),
  5: unit('light-cavalry'),
  6: unit('heavy-cavalry'),
  7: unit('missionary'),
  8: unit('ram'),
  9: unit('catapult'),
}

export const navPictures = {
  village: nav('village'),
  map: nav('map'),
  overview: nav('overview'),
  reports: nav('reports'),
  messages: nav('messages'),
  clan: nav('clan'),
  rankings: nav('rankings'),
  settings: nav('settings'),
}
