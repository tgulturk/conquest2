import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { getObelisk, type MapVillage, type Village } from './api/client'
import AttackForm from './AttackForm'
import Empty from './Empty'
import { duration } from './format'
import { tr } from './i18n/tr'
import Popup from './Popup'
import { useData } from './useData'

type Tab = 'attack' | 'support'

interface Props {
  village: MapVillage
  current: Village
  reload: () => Promise<void>
  onClose: () => void
}

/** The units of a garrison, one picture and count for each kind that stands there. */
function Troops({ units }: { units: (number | string)[] }) {
  const present = units.map((count, i) => [i, Number(count)] as const).filter(([, count]) => count > 0)
  return (
    <ul className="report-army">
      {present.map(([i, count]) => (
        <li key={i} title={tr.unitNames[i + 1]}>
          <img src={`/assets/panel/unit-${i + 1}.webp`} alt={tr.unitNames[i + 1]} />
          <b>{count}</b>
        </li>
      ))}
    </ul>
  )
}

/** The obelisk has a window of its own: who holds it, what it gives, how it is guarded and how to take or defend it. */
export default function ObeliskPopup({ village, current, reload, onClose }: Props) {
  const info = useData(getObelisk, 'obelisk', undefined)
  const data = info.data
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])

  const target = { x: Number(village.x), y: Number(village.y) }
  const rallyPoint = current.buildings.some((building) => Number(building.id) === 6 && Number(building.level) > 0)
  // The obelisk has no owner of its own, so the server marks the holder by relation.
  const mine = village.own || village.relation === 'Own' || village.relation === 'Clan'
  const held = village.owner !== null
  const secondsProtected = data?.protectedUntil ? (Date.parse(data.protectedUntil) - now) / 1000 : 0

  // Clan mates cannot be attacked, and only the holder and the clan of the holder may station troops here.
  const tabs: [Tab, string][] = []
  if (!mine) tabs.push(['attack', tr.attack])
  if (held && mine) tabs.push(['support', tr.support])
  const [picked, setPicked] = useState<Tab>()
  const tab = picked && tabs.some(([key]) => key === picked) ? picked : tabs[0]?.[0]
  const canSend = (stand: boolean) =>
    current.units.some((unit) => Number(unit.home) > 0 && Number(unit.id) !== 10 && (!stand || Number(unit.id) !== 7))

  const bonus = data?.bonusPercent ?? 0
  return (
    <Popup title={tr.obelisk.title} narrow onClose={onClose}>
      <div className="obelisk-hero" role="img" aria-label={tr.obelisk.title} />

      <section className="obelisk-holder">
        <small>{tr.obelisk.holder}</small>
        {held ? (
          <b>
            <Link to={`/oyuncu?ad=${encodeURIComponent(village.owner!)}`}>{village.owner}</Link>
            {village.clanTag && (
              <span>
                {' '}
                [{village.clanTag}] {village.clanName}
              </span>
            )}
          </b>
        ) : (
          <b className="bandits">{tr.obelisk.bandits}</b>
        )}
        <span className="obelisk-coords">
          ({target.x} | {target.y})
        </span>
      </section>

      <ul className="obelisk-bonus" aria-label={tr.obelisk.bonusTitle}>
        {[tr.obelisk.production, tr.obelisk.attack, tr.obelisk.defence].map((label) => (
          <li key={label} className={held ? 'on' : undefined}>
            <b>+%{bonus}</b>
            <span>{label}</span>
          </li>
        ))}
      </ul>
      <p className="obelisk-note">{held ? tr.obelisk.bonusHeld : tr.obelisk.bonusFree}</p>

      {secondsProtected > 0 && (
        <p className="obelisk-protect">
          <b>{tr.obelisk.protected}</b> {duration(secondsProtected)}
        </p>
      )}

      <section className="obelisk-garrison">
        <h4>{tr.obelisk.garrison}</h4>
        {data?.garrisonVisible ? (
          data.supporters && data.supporters.length > 0 ? (
            <ul>
              {data.supporters.map((supporter) => (
                <li key={supporter.player}>
                  <Link to={`/oyuncu?ad=${encodeURIComponent(supporter.player)}`}>{supporter.player}</Link>
                  <Troops units={supporter.units} />
                </li>
              ))}
            </ul>
          ) : (
            <p>{tr.obelisk.noGarrison}</p>
          )
        ) : (
          <p>{tr.obelisk.hidden}</p>
        )}
      </section>

      <ul className="obelisk-rules">
        {tr.obelisk.rules.map((rule) => (
          <li key={rule}>{rule}</li>
        ))}
      </ul>

      {tabs.length > 0 && (
        <div className="village-tabs" role="tablist">
          {tabs.map(([key, label]) => (
            <button key={key} type="button" role="tab" aria-selected={tab === key} onClick={() => setPicked(key)}>
              {label}
            </button>
          ))}
        </div>
      )}
      <div className="village-tab-body" role="tabpanel" hidden={tabs.length === 0}>
        {tab && !rallyPoint && <Empty text={tr.noRallyPoint} />}
        {tab && rallyPoint && !canSend(tab === 'support') && <Empty text={tr.noUnitsHome} />}
        {tab && rallyPoint && canSend(tab === 'support') && (
          <AttackForm village={current} target={target} reload={reload} submitLabel={tr.sendTroops} stand={tab === 'support'} />
        )}
      </div>
    </Popup>
  )
}
