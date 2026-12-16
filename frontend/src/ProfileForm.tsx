import { useState, type ChangeEvent, type FormEvent } from 'react'
import { deleteAvatar, getOwnProfile, setAbout, setAvatar, type Account, type OwnProfile, type Ranking } from './api/client'
import Avatar from './Avatar'
import { errorText } from './errorText'
import { tr } from './i18n/tr'
import { useData } from './useData'

const size = 128
const maxAbout = 500

/** The middle square of the picture, scaled down to a small JPEG, in base64. */
async function shrink(file: File): Promise<string> {
  const bitmap = await createImageBitmap(file).catch(() => null)
  if (!bitmap) throw new Error(tr.avatarUnreadable)
  const side = Math.min(bitmap.width, bitmap.height)
  const canvas = document.createElement('canvas')
  canvas.width = canvas.height = size
  const context = canvas.getContext('2d')!
  // JPEG has no transparency, which would otherwise come out black.
  context.fillStyle = '#2e1e11'
  context.fillRect(0, 0, size, size)
  context.imageSmoothingQuality = 'high'
  context.drawImage(bitmap, (bitmap.width - side) / 2, (bitmap.height - side) / 2, side, side, 0, 0, size, size)
  bitmap.close()
  return canvas.toDataURL('image/jpeg', 0.85).split(',')[1]
}

/** The player's own picture and description, as others will see them. */
export default function ProfileForm({ account, ranking }: { account: Account; ranking: Ranking | undefined }) {
  const [version, setVersion] = useState(0)
  const { data, error } = useData(getOwnProfile, `own-profile-${version}`, undefined)
  // Held here: the fields are remounted by the reload that follows a save.
  const [status, setStatus] = useState('')
  if (error)
    return (
      <p className="error" role="alert">
        {error}
      </p>
    )
  return (
    <>
      {data && <Fields account={account} ranking={ranking} saved={data} setStatus={setStatus} reload={() => setVersion(version + 1)} />}
      {status && (
        <p className="profile-status" role="status">
          {status}
        </p>
      )}
    </>
  )
}

interface FieldsProps {
  account: Account
  ranking: Ranking | undefined
  saved: OwnProfile
  setStatus: (status: string) => void
  reload: () => void
}

function Fields({ account, ranking, saved, setStatus, reload }: FieldsProps) {
  const [about, setText] = useState(saved.about)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true)
    setError('')
    setStatus('')
    try {
      await action()
      setStatus(tr.profileSaved)
      reload()
    } catch (caught) {
      setError(caught instanceof Error && caught.message === tr.avatarUnreadable ? caught.message : errorText(caught))
    } finally {
      setBusy(false)
    }
  }

  const pick = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (file) void run(async () => setAvatar(await shrink(file)))
  }

  const save = (event: FormEvent) => {
    event.preventDefault()
    void run(() => setAbout(about))
  }

  return (
    <>
      <div className="profile-card">
        <div className="avatar-edit">
          <Avatar name={account.userName} version={saved.avatarVersion} large />
          <label className="avatar-pick" title={tr.avatarChoose}>
            <svg viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round">
              <path d="M4 8h3l2-3h6l2 3h3v11H4z" />
              <circle cx="12" cy="13" r="3.5" />
            </svg>
            <input type="file" aria-label={tr.avatarChoose} accept="image/png,image/jpeg,image/webp" disabled={busy} onChange={pick} />
          </label>
        </div>
        <div className="profile-who">
          <b>{account.userName}</b>
          <span>{account.email}</span>
          {saved.avatarVersion != null && (
            <button type="button" className="avatar-remove" disabled={busy} onClick={() => void run(deleteAvatar)}>
              {tr.avatarRemove}
            </button>
          )}
        </div>
        {ranking && (
          <dl className="stats">
            <div>
              <dt>{tr.rank}</dt>
              <dd>{ranking.rank}</dd>
            </div>
            <div>
              <dt>{tr.points}</dt>
              <dd>{Number(ranking.points).toLocaleString('tr-TR')}</dd>
            </div>
            <div>
              <dt>{tr.villageCount}</dt>
              <dd>{ranking.villages}</dd>
            </div>
          </dl>
        )}
      </div>
      <form className="about-card" onSubmit={save}>
        <h3>{tr.about}</h3>
        <textarea
          aria-label={tr.about}
          placeholder={tr.aboutHint}
          rows={4}
          maxLength={maxAbout}
          value={about}
          onChange={(e) => setText(e.target.value)}
        />
        <div className="about-foot">
          <small>
            {about.length} / {maxAbout}
          </small>
          <button type="submit" disabled={busy || about === saved.about}>
            {tr.aboutSave}
          </button>
        </div>
      </form>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
    </>
  )
}
