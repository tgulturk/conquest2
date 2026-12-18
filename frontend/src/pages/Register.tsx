import { Link } from 'react-router'
import { register } from '../api/client'
import AuthForm from '../AuthForm'
import { tr } from '../i18n/tr'

export default function Register() {
  return (
    <AuthForm
      captcha
      title={tr.register}
      submit={tr.register}
      done={tr.registered}
      fields={[
        { name: 'userName', label: tr.userName, type: 'text', autoComplete: 'username' },
        { name: 'email', label: tr.email, type: 'email', autoComplete: 'email' },
        { name: 'password', label: tr.password, type: 'password', autoComplete: 'new-password', hint: tr.passwordHint },
      ]}
      onSubmit={(v) => register({ userName: v.userName, email: v.email, password: v.password }, v.turnstile)}
    >
      <Link to="/giris">{tr.backToLogin}</Link>
    </AuthForm>
  )
}
