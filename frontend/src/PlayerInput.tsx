import { useId, useState, type KeyboardEvent } from 'react'
import { getRankings } from './api/client'
import Avatar from './Avatar'
import { tr } from './i18n/tr'
import { useData } from './useData'

const fold = (text: string) => text.trim().toLocaleLowerCase('tr-TR')

interface Props {
  label: string
  value: string
  onChange: (value: string) => void
  /** The label is only for screen readers, when the surroundings already say what the field is. */
  hideLabel?: boolean
}

/** A field for a player's name, which lists the players matching what has been typed so far. */
export default function PlayerInput({ label, value, onChange, hideLabel }: Props) {
  const id = useId()
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const players = useData(getRankings, 'rankings', undefined)

  const typed = fold(value)
  const matches = (players.data ?? [])
    .filter((player) => fold(player.name).includes(typed))
    // Names that start with the text come first.
    .sort((a, b) => Number(fold(b.name).startsWith(typed)) - Number(fold(a.name).startsWith(typed)))
  const shown = open && matches.length > 0

  const choose = (name: string) => {
    onChange(name)
    setOpen(false)
  }

  const move = (to: number) => {
    setActive(to)
    document.getElementById(`${id}-${to}`)?.scrollIntoView({ block: 'nearest' })
  }

  const onKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      if (!shown) setOpen(true)
      else move((active + (event.key === 'ArrowDown' ? 1 : matches.length - 1)) % matches.length)
    } else if (event.key === 'Enter' && shown && matches[active]) {
      event.preventDefault()
      choose(matches[active].name)
    } else if (event.key === 'Escape' && shown) {
      // Closes the list only, not the window around it.
      event.stopPropagation()
      setOpen(false)
    }
  }

  return (
    <div className="player-input">
      <label htmlFor={id} className={hideLabel ? 'sr-only' : undefined}>
        {label}
      </label>
      <input
        id={id}
        required
        autoComplete="off"
        role="combobox"
        aria-autocomplete="list"
        aria-expanded={shown}
        aria-controls={`${id}-list`}
        aria-activedescendant={shown ? `${id}-${active}` : undefined}
        value={value}
        onChange={(e) => {
          onChange(e.target.value)
          setActive(0)
          setOpen(true)
        }}
        onFocus={() => setOpen(true)}
        onClick={() => setOpen(true)}
        onBlur={() => setOpen(false)}
        onKeyDown={onKeyDown}
      />
      {shown && (
        <ul id={`${id}-list`} role="listbox" aria-label={tr.player}>
          {matches.map((player, index) => (
            <li
              key={player.name}
              id={`${id}-${index}`}
              role="option"
              aria-selected={index === active}
              // Before the input loses focus, which would close the list under the pointer.
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => choose(player.name)}
            >
              <Avatar name={player.name} version={player.avatarVersion} />
              <span>{player.name}</span>
              {player.clan && <small>[{player.clan}]</small>}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
