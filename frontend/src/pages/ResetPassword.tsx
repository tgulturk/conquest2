import { Link, useSearchParams } from 'react-router'
import { resetPassword } from '../api/client'
import AuthForm from '../AuthForm'
import { tr } from '../i18n/tr'

export default function ResetPassword() {
  const [params] = useSearchParams()

  return (
    <AuthForm
      title={tr.resetPassword}
      submit={tr.resetPassword}
      done={tr.passwordChanged}
      fields={[
        { name: 'password', label: tr.newPassword, type: 'password', autoComplete: 'new-password', hint: tr.passwordHint },
      ]}
      onSubmit={(v) =>
        resetPassword({ userId: params.get('userId') ?? '', token: params.get('token') ?? '', password: v.password })
      }
    >
      <Link to="/giris">{tr.backToLogin}</Link>
    </AuthForm>
  )
}
