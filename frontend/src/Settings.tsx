import { useState, type FormEvent } from 'react'
import { changeEmail, changePassword, deleteAccount, getAccount, getRankings } from './api/client'
import { confirm } from './confirm'
import { tr } from './i18n/tr'
import ProfileForm from './ProfileForm'
import PushSettings from './PushSettings'
import { chooseQuality, detectedQuality, qualityChoice } from './quality'
import { useAction } from './useAction'
import { useData } from './useData'
import Notice from './Notice'

interface Props {
  tab: keyof typeof tr.settingsTabs
  loadedAt: number | undefined
  reload: () => Promise<void>
}

export default function Settings({ tab, loadedAt, reload }: Props) {
  const account = useData(getAccount, 'account', loadedAt)
  const rankings = useData(getRankings, 'rankings', loadedAt)
  const own = rankings.data?.find((row) => row.name === account.data?.userName)

  return (
    <section>
      {account.error && (
        <Notice message={account.error} />
      )}
      {tab === 'profil' && account.data && <ProfileForm account={account.data} ranking={own} />}

      {tab === 'parola' && (
      <Form
        key="parola"
        title={tr.changePassword}
        fields={[
          ['currentPassword', tr.currentPassword, 'password', 'current-password'],
          ['newPassword', tr.newPassword, 'password', 'new-password'],
          ['again', tr.newPasswordAgain, 'password', 'new-password'],
        ]}
        check={(v) => (v.newPassword === v.again ? '' : tr.passwordsDiffer)}
        submit={(v) => changePassword({ currentPassword: v.currentPassword, newPassword: v.newPassword })}
        done={tr.passwordSaved}
        reload={reload}
      />
      )}
      {tab === 'eposta' && (
      <Form
        key="eposta"
        title={tr.changeEmail}
        fields={[
          ['email', tr.newEmail, 'email', 'email'],
          ['password', tr.password, 'password', 'current-password'],
        ]}
        submit={(v) => changeEmail({ email: v.email, password: v.password })}
        done={tr.emailLinkSent}
        reload={reload}
      />
      )}

      {tab === 'girisler' && (
      <ul className="rows">
        {account.data?.logins.map((login) => (
          <li key={`${login.at}${login.ipAddress}`}>
            <span>{new Date(login.at).toLocaleString('tr-TR')}</span>
            <span>
              {login.ipAddress}
              {!login.succeeded && ` · ${tr.failed}`}
            </span>
          </li>
        ))}
      </ul>
      )}

      {tab === 'goruntu' && (
        <>
          <h3>{tr.pictureQuality}</h3>
          <p>{tr.pictureQualityHint}</p>
          <fieldset className="choices" aria-label={tr.pictureQuality}>
            {(['auto', 'high', 'mid', 'low'] as const).map((choice) => (
              <label key={choice}>
                <input type="radio" name="quality" checked={choice === qualityChoice()} onChange={() => chooseQuality(choice)} />
                {tr.pictureQualityOptions[choice]}
                {choice === 'auto' && qualityChoice() === 'auto' && ` (${tr.pictureQualityOptions[detectedQuality()]})`}
              </label>
            ))}
          </fieldset>
        </>
      )}

      {tab === 'bildirim' && <PushSettings reload={reload} />}

      {tab === 'hesap' && (
      <Form
        key="hesap"
        title={tr.deleteAccount}
        hint={tr.deleteAccountHint}
        fields={[['password', tr.password, 'password', 'current-password']]}
        check={async () => ((await confirm(tr.deleteAccountConfirm)) ? '' : null)}
        // A full load: nothing of the deleted account stays in the page.
        submit={(v) => deleteAccount(v.password).then(() => window.location.assign('/giris'))}
        done=""
        reload={reload}
      />
      )}
    </section>
  )
}

interface FormProps {
  title: string
  hint?: string
  fields: [name: string, label: string, type: string, autoComplete: string][]
  /** An error to show instead of submitting, or null to stop silently. */
  check?: (values: Record<string, string>) => string | null | Promise<string | null>
  submit: (values: Record<string, string>) => Promise<unknown>
  done: string
  reload: () => Promise<void>
}

function Form({ title, hint, fields, check, submit, done, reload }: FormProps) {
  const [values, setValues] = useState<Record<string, string>>({})
  const [status, setStatus] = useState('')
  const [refused, setRefused] = useState('')
  const { error, busy, run, clear } = useAction(reload)

  const send = async (event: FormEvent) => {
    event.preventDefault()
    setStatus('')
    const problem = check ? await check(values) : ''
    setRefused(problem ?? '')
    if (problem !== '') return
    void run(async () => {
      await submit(values)
      setValues({})
      setStatus(done)
    })
  }

  return (
    <>
      <h3>{title}</h3>
      {hint && <p>{hint}</p>}
      <form onSubmit={send}>
        {fields.map(([name, label, type, autoComplete]) => (
          <label key={name}>
            {label}
            <input
              required
              type={type}
              autoComplete={autoComplete}
              value={values[name] ?? ''}
              onChange={(e) => setValues({ ...values, [name]: e.target.value })}
            />
          </label>
        ))}
        {(refused || error) && (
          <Notice message={refused || error} onClose={() => {
              clear()
              setRefused('')
            }} />
        )}
        {status && <p role="status">{status}</p>}
        <button type="submit" disabled={busy}>
          {title}
        </button>
      </form>
    </>
  )
}
