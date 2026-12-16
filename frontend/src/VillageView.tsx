import { useEffect } from 'react'
import { useSearchParams } from 'react-router'
import type { Village } from './api/client'
import type { Unread } from './VillageScene'
import BuildingScreen from './BuildingScreen'
import { tr } from './i18n/tr'
import Popup from './Popup'
import VillageScene from './VillageScene'

interface Props {
  village: Village
  /** The player's other villages. */
  others: Village[]
  /** All of them, the open one included. */
  villages: Village[]
  notices: Unread | undefined
  elapsed: number
  reload: () => Promise<void>
}

/** The village from above, filling the screen; a building opens its own screen. */
export default function VillageView({ village, others, villages, notices, elapsed, reload }: Props) {
  const [params, setParams] = useSearchParams()
  const open = village.buildings.find((building) => Number(building.id) === Number(params.get('bina')))
  const openId = open ? Number(open.id) : null

  const show = (id: number | null) =>
    setParams((old) => {
      if (id === null) old.delete('bina')
      else old.set('bina', String(id))
      return old
    })

  // In braces: scrollTo returns a promise in newer browsers, which an effect must not.
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [openId])

  return (
    <>
      <VillageScene village={village} villages={villages} notices={notices} elapsed={elapsed} reload={reload} onSelect={show} />
      {open && (
        <Popup title={tr.buildingNames[Number(open.id)]} onClose={() => show(null)}>
          <BuildingScreen
            key={openId}
            village={village}
            others={others}
            building={open}
            elapsed={elapsed}
            reload={reload}
            show={show}
          />
        </Popup>
      )}
    </>
  )
}
