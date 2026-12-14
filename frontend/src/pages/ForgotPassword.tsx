import { Link } from 'react-router'
import { forgotPassword } from '../api/client'
import AuthForm from '../AuthForm'
import { tr } from '../i18n/tr'

export default function ForgotPassword() {
  return (
    <AuthForm
      title={tr.forgotPassword}
      submit={tr.sendLink}
      done={tr.resetSent}
      fields={[{ name: 'email', label: tr.email, type: 'email', autoComplete: 'email' }]}
      onSubmit={(v) => forgotPassword(v.email)}
    >
      <Link to="/giris">{tr.backToLogin}</Link>
    </AuthForm>
  )
}
