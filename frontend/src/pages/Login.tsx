import { useState } from 'react'
import { Link } from 'react-router'
import { login, resendConfirmation } from '../api/client'
import AuthForm from '../AuthForm'
import { errorText } from '../errorText'
import { tr } from '../i18n/tr'
import News from '../News'

export default function Login({ onSignedIn }: { onSignedIn: () => Promise<void> }) {
  const [notice, setNotice] = useState('')

  return (
    <AuthForm
      captcha
      title={tr.login}
      submit={tr.login}
      fields={[
        { name: 'userNameOrEmail', label: tr.userNameOrEmail, type: 'text', autoComplete: 'username' },
        { name: 'password', label: tr.password, type: 'password', autoComplete: 'current-password' },
      ]}
      onSubmit={async (v) => {
        await login({ userNameOrEmail: v.userNameOrEmail, password: v.password }, v.turnstile)
        await onSignedIn()
      }}
      errorAction={(codes, v) => {
        // Only an address can be re-sent to.
        if (!codes.includes('EmailNotConfirmed') || !v.userNameOrEmail.includes('@')) return null
        return (
          <>
            <button
              type="button"
              onClick={() =>
                resendConfirmation(v.userNameOrEmail).then(
                  () => setNotice(tr.confirmationSent),
                  (error: unknown) => setNotice(errorText(error)),
                )
              }
            >
              {tr.resendConfirmation}
            </button>
            {notice && <p role="status">{notice}</p>}
          </>
        )
      }}
    >
      <Link to="/kayit">{tr.register}</Link>
      <Link to="/parolami-unuttum">{tr.forgotPassword}</Link>
      <News />
    </AuthForm>
  )
}
