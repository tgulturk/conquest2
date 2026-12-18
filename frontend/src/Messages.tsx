import React, { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import {
  deleteMessages,
  getMessages,
  getRankings,
  readMessages,
  restoreMessages,
  sendMessage,
  type MailItem,
  type Mailbox,
} from './api/client'
import Avatar from './Avatar'
import { tr } from './i18n/tr'
import PlayerInput from './PlayerInput'
import { useAction } from './useAction'
import { useData } from './useData'
import Notice from './Notice'

interface Props {
  loadedAt: number | undefined
  reload: () => Promise<void>
}

interface Draft {
  to: string
  subject: string
  body: string
}

const empty: Draft = { to: '', subject: '', body: '' }

export default function Messages({ loadedAt, reload }: Props) {
  // Set by "write a message" on a player's profile.
  const recipient = useSearchParams()[0].get('kime')
  const [box, setBox] = useState<Mailbox>('Inbox')
  const [draft, setDraft] = useState<Draft | null>(recipient ? { ...empty, to: recipient } : null)
  const [picked, setPicked] = useState<number[]>([])
  const [sent, setSent] = useState(false)
  // All three at once: a box fetched only when its tab is pressed shows nothing until it arrives,
  // and the window shrinks and grows again.
  const boxes = {
    Inbox: useData(() => getMessages('Inbox'), 'Inbox', loadedAt),
    Outbox: useData(() => getMessages('Outbox'), 'Outbox', loadedAt),
    Trash: useData(() => getMessages('Trash'), 'Trash', loadedAt),
  }
  const messages = boxes[box]
  // The ranking is the one list that carries the players' pictures.
  const rankings = useData(getRankings, 'rankings', loadedAt)
  const { error, busy, run, clear } = useAction(reload)
  const chosen = picked.filter((id) => messages.data?.some((m) => Number(m.id) === id))
  const message = error || messages.error

  const open = (next: Mailbox) => {
    setBox(next)
    setDraft(null)
    setPicked([])
    setSent(false)
  }

  const write = (next: Draft) => {
    setDraft(next)
    setSent(false)
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (draft)
      void run(() =>
        sendMessage(draft).then(() => {
          setDraft(null)
          setSent(true)
        }),
      )
  }

  const act = (action: (ids: number[]) => Promise<void>, ids: number[]) =>
    run(() => action(ids).then(() => setPicked([])))
  const remove = (ids: number[]) => deleteMessages(box, ids)

  const items = messages.data ?? []
  const all = items.length > 0 && chosen.length === items.length

  return (
    <section className="mail">
      <div className="mail-bar">
        <div className="mail-boxes">
          {(['Inbox', 'Outbox', 'Trash'] as const).map((value) => (
            <button key={value} type="button" aria-pressed={!draft && box === value} onClick={() => open(value)}>
              <Icon name={value} />
              <span>{tr.boxes[value]}</span>
            </button>
          ))}
        </div>
        <button type="button" className="primary mail-compose" aria-pressed={draft !== null} onClick={() => write(empty)}>
          <Icon name="compose" />
          <span>{tr.compose}</span>
        </button>
      </div>
      {message && (
        <Notice message={message} onClose={clear} />
      )}
      {sent && (
        <p className="profile-status" role="status">
          {tr.messageSent}
        </p>
      )}
      {draft ? (
        <form className="mail-form" onSubmit={submit}>
          <PlayerInput label={tr.to} value={draft.to} onChange={(to) => setDraft({ ...draft, to })} />
          <label>
            {tr.subject}
            <input
              required
              maxLength={100}
              value={draft.subject}
              onChange={(e) => setDraft({ ...draft, subject: e.target.value })}
            />
          </label>
          <label>
            {tr.messageBody}
            <textarea
              required
              rows={8}
              maxLength={2000}
              value={draft.body}
              onChange={(e) => setDraft({ ...draft, body: e.target.value })}
            />
          </label>
          <div className="mail-form-foot">
            <small>{draft.body.length} / 2000</small>
            <button type="button" disabled={busy} onClick={() => setDraft(null)}>
              {tr.mailCancel}
            </button>
            <button type="submit" disabled={busy}>
              {tr.send}
            </button>
          </div>
        </form>
      ) : messages.data?.length === 0 ? (
        <div className="mail-empty">
          <Icon name={box} />
          <p>{tr.noMessages}</p>
        </div>
      ) : (
        items.length > 0 && (
          <>
            <div className="mail-actions">
              <label>
                <input
                  type="checkbox"
                  checked={all}
                  onChange={(e) => setPicked(e.target.checked ? items.map((m) => Number(m.id)) : [])}
                />
                {tr.selectAll}
              </label>
              {chosen.length > 0 && (
                <>
                  {box === 'Trash' && (
                    <button type="button" disabled={busy} onClick={() => act(restoreMessages, chosen)}>
                      {tr.restore}
                    </button>
                  )}
                  <button type="button" disabled={busy} onClick={() => act(remove, chosen)}>
                    {tr.delete} ({chosen.length})
                  </button>
                </>
              )}
            </div>
            <ul className="mail-list">
              {items.map((item) => (
                <Item
                  key={`${box}:${item.id}`}
                  item={item}
                  box={box}
                  avatar={rankings.data?.find((row) => row.name === item.other)?.avatarVersion ?? null}
                  picked={picked.includes(Number(item.id))}
                  onPick={(on) =>
                    setPicked(on ? [...picked, Number(item.id)] : picked.filter((id) => id !== Number(item.id)))
                  }
                  onOpen={() => {
                    if (box === 'Inbox' && !item.read) void run(() => readMessages([Number(item.id)]))
                  }}
                  onWrite={write}
                />
              ))}
            </ul>
          </>
        )
      )}
    </section>
  )
}

const icons = {
  Inbox: 'M3 13l3-8h12l3 8v6H3zM3 13h5l1.5 3h5L16 13h5',
  Outbox: 'M21 3L3 10.5l7 2.5 2.5 7zM10 13l11-10',
  Trash: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v5M14 11v5',
  compose: 'M4 20h4L20 8l-4-4L4 16zM14 6l4 4',
}

function Icon({ name }: { name: keyof typeof icons }) {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
      <path d={icons[name]} />
    </svg>
  )
}

interface ItemProps {
  item: MailItem
  box: Mailbox
  avatar: React.ComponentProps<typeof Avatar>['version']
  picked: boolean
  onPick: (on: boolean) => void
  onOpen: () => void
  onWrite: (draft: Draft) => void
}

const profile = (name: string) => `/oyuncu?ad=${encodeURIComponent(name)}`

function Item({ item, box, avatar, picked, onPick, onOpen, onWrite }: ItemProps) {
  const other = item.other ?? tr.deletedPlayer
  const unread = box === 'Inbox' && !item.read
  return (
    <li className={unread ? 'mail-item unread' : 'mail-item'}>
      <input type="checkbox" aria-label={tr.select} checked={picked} onChange={(e) => onPick(e.target.checked)} />
      <details onToggle={(e) => e.currentTarget.open && onOpen()}>
        <summary>
          {item.other ? (
            <Link className="mail-face" to={profile(item.other)} aria-label={item.other} title={item.other}>
              <Avatar name={other} version={avatar} />
            </Link>
          ) : (
            <Avatar name={other} version={avatar} />
          )}
          <span className="mail-head">
            <b>{item.subject}</b>
            <small>
              {box === 'Outbox' ? tr.to : tr.from}: {item.other ? <Link to={profile(item.other)}>{other}</Link> : other}
            </small>
          </span>
          <time>{new Date(item.sentAt).toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' })}</time>
        </summary>
        <p className="mail-body">{item.body}</p>
        {box === 'Inbox' && (
          <div className="mail-reply">
            {item.other && (
              <button
                type="button"
                className="primary"
                onClick={() => onWrite({ to: item.other ?? '', subject: `[RE:] ${item.subject}`, body: '' })}
              >
                {tr.reply}
              </button>
            )}
            <button type="button" onClick={() => onWrite({ to: '', subject: `[FWD:] ${item.subject}`, body: item.body })}>
              {tr.forward}
            </button>
          </div>
        )}
      </details>
    </li>
  )
}
