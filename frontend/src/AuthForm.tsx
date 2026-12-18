import { useEffect, useRef, useState, type ReactNode, type SubmitEvent } from 'react'
import { ApiError, getTurnstileKey } from './api/client'
import { errorText } from './errorText'
import Turnstile, { type TurnstileHandle } from './Turnstile'
import Notice from './Notice'

export type Values = Record<string, string>

export interface Field {
  name: string
  label: string
  type: 'text' | 'email' | 'password'
  autoComplete: string
  hint?: string
}

interface Props {
  title: string
  fields: Field[]
  submit: string
  onSubmit: (values: Values) => Promise<void>
  /** Shown in place of the form once the request succeeds. */
  done?: string
  /** Asks for Cloudflare Turnstile, when the server has it on. The answer goes to onSubmit as `turnstile`. */
  captcha?: boolean
  children?: ReactNode
  errorAction?: (codes: string[], values: Values) => ReactNode
}

export default function AuthForm({ title, fields, submit, onSubmit, done, captcha, children, errorAction }: Props) {
  const [values, setValues] = useState<Values>({})
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)
  const [succeeded, setSucceeded] = useState(false)
  const [siteKey, setSiteKey] = useState<string | null>(null)
  const [token, setToken] = useState('')
  const widget = useRef<TurnstileHandle>(null)

  useEffect(() => {
    if (captcha) getTurnstileKey().then(setSiteKey, () => {})
  }, [captcha])

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)

    try {
      await onSubmit({ ...values, turnstile: token })
      setSucceeded(true)
    } catch (caught) {
      setError(caught)
      // A token works once.
      widget.current?.reset()
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="card">
      <img className="card-logo" src="/assets/logo-small.webp" alt="Conquest" />
      <h1>{title}</h1>
      {succeeded && done ? (
        <p role="status">{done}</p>
      ) : (
        <form onSubmit={handleSubmit}>
          {fields.map((field) => (
            <label key={field.name}>
              {field.label}
              <input
                name={field.name}
                type={field.type}
                autoComplete={field.autoComplete}
                value={values[field.name] ?? ''}
                onChange={(event) => setValues({ ...values, [field.name]: event.target.value })}
                required
              />
              {field.hint && <small>{field.hint}</small>}
            </label>
          ))}
          {error !== null && (
            <Notice message={errorText(error)} seconds={0} onClose={() => setError(null)} />
          )}
          {error instanceof ApiError && errorAction?.(error.codes, values)}
          {siteKey && <Turnstile ref={widget} siteKey={siteKey} onToken={setToken} />}
          <button type="submit" disabled={busy || (siteKey !== null && !token)}>
            {submit}
          </button>
        </form>
      )}
      <nav>{children}</nav>
    </main>
  )
}
