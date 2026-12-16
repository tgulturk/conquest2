import { useState, type ReactNode, type SubmitEvent } from 'react'
import { ApiError } from './api/client'
import { errorText } from './errorText'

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
  children?: ReactNode
  errorAction?: (codes: string[], values: Values) => ReactNode
}

export default function AuthForm({ title, fields, submit, onSubmit, done, children, errorAction }: Props) {
  const [values, setValues] = useState<Values>({})
  const [error, setError] = useState<unknown>(null)
  const [busy, setBusy] = useState(false)
  const [succeeded, setSucceeded] = useState(false)

  async function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError(null)

    try {
      await onSubmit(values)
      setSucceeded(true)
    } catch (caught) {
      setError(caught)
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
            <p className="error" role="alert">
              {errorText(error)}
            </p>
          )}
          {error instanceof ApiError && errorAction?.(error.codes, values)}
          <button type="submit" disabled={busy}>
            {submit}
          </button>
        </form>
      )}
      <nav>{children}</nav>
    </main>
  )
}
