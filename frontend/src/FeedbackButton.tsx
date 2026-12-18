import { useCallback, useState, type FormEvent } from 'react'
import { createPortal } from 'react-dom'
import { sendFeedback } from './api/client'
import { errorText } from './errorText'
import { tr } from './i18n/tr'
import Popup from './Popup'
import Notice from './Notice'

const kinds = ['Bug', 'Suggestion']

/** The small button in the bottom right corner, for reporting a bug or suggesting something. */
export default function FeedbackButton() {
  const [open, setOpen] = useState(false)
  const close = useCallback(() => setOpen(false), [])
  // Kept while the window is shut, so that closing it by mistake loses nothing.
  const [kind, setKind] = useState(kinds[0])
  const [body, setBody] = useState('')
  const [error, setError] = useState('')
  const [sent, setSent] = useState(false)
  const [busy, setBusy] = useState(false)

  const send = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError('')
    setSent(false)
    try {
      await sendFeedback({ kind, body })
      setBody('')
      setSent(true)
    } catch (caught) {
      setError(errorText(caught))
    }
    setBusy(false)
  }

  return (
    <>
      <button
        type="button"
        className="scene-bug"
        aria-label={tr.feedback.button}
        title={tr.feedback.button}
        onClick={() => {
          setError('')
          setSent(false)
          setOpen(true)
        }}
      >
        <svg
          viewBox="0 0 24 24"
          aria-hidden="true"
          fill="none"
          stroke="currentColor"
          strokeWidth={2}
          strokeLinecap="round"
          strokeLinejoin="round"
        >
          <path d="M8 8a4 4 0 0 1 8 0zM6 11h12v4a6 6 0 0 1-12 0zM12 11v10M9.5 4.8 8 2.5M14.5 4.8 16 2.5M6 14.5H2.5M18 14.5h3.5M6.5 11 3.5 8M17.5 11l3-3M7.2 18.5l-3 2.5M16.8 18.5l3 2.5" />
        </svg>
      </button>
      {open &&
        createPortal(
          <Popup narrow title={tr.feedback.title} onClose={close}>
            <form className="feedback-form" onSubmit={send}>
              <fieldset className="choices" aria-label={tr.feedback.kind}>
                {kinds.map((value) => (
                  <label key={value}>
                    <input type="radio" name="feedback-kind" checked={value === kind} onChange={() => setKind(value)} />
                    {tr.feedback.kinds[value]}
                  </label>
                ))}
              </fieldset>
              <label>
                {tr.feedback.message}
                <textarea
                  required
                  rows={6}
                  maxLength={2000}
                  placeholder={tr.feedback.placeholders[kind]}
                  value={body}
                  onChange={(event) => {
                    setBody(event.target.value)
                    setSent(false)
                  }}
                />
              </label>
              {error && (
                <Notice message={error} onClose={() => setError('')} />
              )}
              {sent && <p role="status">{tr.feedback.sent}</p>}
              <button type="submit" disabled={busy}>
                {tr.feedback.send}
              </button>
            </form>
          </Popup>,
          document.body,
        )}
    </>
  )
}
