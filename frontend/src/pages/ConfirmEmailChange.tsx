import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { confirmEmailChange } from '../api/client'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'

export default function ConfirmEmailChange() {
  const [params] = useSearchParams()
  const [message, setMessage] = useState<string>(tr.loading)
  const sent = useRef(false)

  useEffect(() => {
    // Sent once: two requests at the same moment would fight over the CSRF cookie.
    if (sent.current) return
    sent.current = true

    confirmEmailChange({
      userId: params.get('userId') ?? '',
      email: params.get('email') ?? '',
      token: params.get('token') ?? '',
    }).then(
      () => setMessage(tr.emailChanged),
      (error: unknown) => setMessage(errorText(error)),
    )
  }, [params])

  return (
    <main className="card">
      <img className="card-logo" src="/assets/logo-small.webp" alt="Conquest" />
      <h1>{tr.title}</h1>
      <p role="status">{message}</p>
      <nav>
        <Link to="/">{tr.backToGame}</Link>
      </nav>
    </main>
  )
}
