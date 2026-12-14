import { useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import {
  deleteMessages,
  getMessages,
  readMessages,
  restoreMessages,
  sendMessage,
  type MailItem,
  type Mailbox,
} from './api/client'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import { useData } from './useData'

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
  const messages = useData(() => getMessages(box), box, loadedAt)
  const { error, busy, run } = useAction(reload)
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

  return (
    <section>
      <h2>{tr.messages}</h2>
      <div className="toolbar">
        {(['Inbox', 'Outbox', 'Trash'] as const).map((value) => (
          <button key={value} type="button" aria-pressed={!draft && box === value} onClick={() => open(value)}>
            {tr.boxes[value]}
          </button>
        ))}
        <button type="button" aria-pressed={draft !== null} onClick={() => write(empty)}>
          {tr.compose}
        </button>
      </div>
      {message && (
        <p className="error" role="alert">
          {message}
        </p>
      )}
      {sent && <p role="status">{tr.messageSent}</p>}
      {draft ? (
        <form onSubmit={submit}>
          <label>
            {tr.to}
            <input required value={draft.to} onChange={(e) => setDraft({ ...draft, to: e.target.value })} />
          </label>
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
          <button type="submit" disabled={busy}>
            {tr.send}
          </button>
        </form>
      ) : (
        <>
          <div className="toolbar">
            <button type="button" disabled={busy || chosen.length === 0} onClick={() => act(remove, chosen)}>
              {tr.delete}
            </button>
            {box === 'Trash' && (
              <button type="button" disabled={busy || chosen.length === 0} onClick={() => act(restoreMessages, chosen)}>
                {tr.restore}
              </button>
            )}
          </div>
          {messages.data?.length === 0 && <p>{tr.noMessages}</p>}
          {messages.data?.map((item) => (
            <Item
              key={`${box}:${item.id}`}
              item={item}
              box={box}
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
        </>
      )}
    </section>
  )
}

interface ItemProps {
  item: MailItem
  box: Mailbox
  picked: boolean
  onPick: (on: boolean) => void
  onOpen: () => void
  onWrite: (draft: Draft) => void
}

function Item({ item, box, picked, onPick, onOpen, onWrite }: ItemProps) {
  const other = item.other ?? tr.deletedPlayer
  return (
    <div className="report pick">
      <input type="checkbox" aria-label={tr.select} checked={picked} onChange={(e) => onPick(e.target.checked)} />
      <details
        className={box === 'Inbox' && !item.read ? 'unread' : ''}
        onToggle={(e) => e.currentTarget.open && onOpen()}
      >
        <summary>
          {item.subject}
          <br />
          <small>
            {box === 'Outbox' ? tr.to : tr.from}: {other} · {new Date(item.sentAt).toLocaleString('tr-TR')}
          </small>
        </summary>
        <p className="body">{item.body}</p>
        {box === 'Inbox' && (
          <div className="toolbar">
            {item.other && (
              <button
                type="button"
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
    </div>
  )
}
