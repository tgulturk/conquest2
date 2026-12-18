import { Fragment, useEffect, useRef, useState, type FormEvent } from 'react'
import Empty from './Empty'
import PlayerInput from './PlayerInput'
import { Link, useSearchParams } from 'react-router'
import {
  acceptAlliance,
  acceptInvite,
  ClanRole,
  createClan,
  deleteChatLine,
  describeClan,
  Diplomacy,
  disbandClan,
  getChat,
  getClan,
  getClanRankings,
  getInvites,
  getMyClan,
  getRankings,
  inviteToClan,
  kickMember,
  leaveClan,
  pinChatLine,
  removeInvite,
  say,
  setRelation,
  setRole,
  transferClan,
  type ClanDetails,
} from './api/client'
import Avatar from './Avatar'
import { confirm } from './confirm'
import { tr } from './i18n/tr'
import { useAction } from './useAction'
import { useData } from './useData'
import Notice from './Notice'

interface Props {
  loadedAt: number | undefined
  reload: () => Promise<void>
}

type Tab = 'general' | 'members' | 'diplomacy' | 'chat'

const roleName = (role: number | string) => tr.clanRoles[Number(role)] ?? ''

function Failure({ message, onClose }: { message: string; onClose?: () => void }) {
  return message ? <Notice message={message} onClose={onClose} /> : null
}

/** The pictures of players by name: the ranking is the one list that carries them. */
function useAvatars(loadedAt: number | undefined) {
  const rankings = useData(getRankings, 'rankings', loadedAt)
  return (name: string | null) => rankings.data?.find((row) => row.name === name)?.avatarVersion ?? null
}

function Banner({ name, tag, rank, points, members }: { name: string; tag: string; rank: number | string; points: number | string; members: number }) {
  return (
    <header className="clan-banner">
      <span className="clan-crest" aria-hidden="true">
        {tag}
      </span>
      <div>
        <h2>
          [{tag}] {name}
        </h2>
        <dl className="clan-stats">
          <div>
            <dt>{tr.rank}</dt>
            <dd>{rank}</dd>
          </div>
          <div>
            <dt>{tr.points}</dt>
            <dd>{points}</dd>
          </div>
          <div>
            <dt>{tr.members}</dt>
            <dd>{members}</dd>
          </div>
        </dl>
      </div>
    </header>
  )
}

/** Another clan, as anyone sees it. */
function Profile({ id, loadedAt }: { id: string; loadedAt: number | undefined }) {
  const clan = useData(() => getClan(id), `clan-${id}`, loadedAt)
  const profile = clan.data
  const avatar = useAvatars(loadedAt)
  return (
    <section>
      <Failure message={clan.error} />
      {profile && (
        <article>
          <Banner name={profile.name} tag={profile.tag} rank={profile.rank} points={profile.points} members={profile.members.length} />
          {profile.description && <p className="clan-about">{profile.description}</p>}
          <ul className="rows">
            {profile.members.map((member) => (
              <li key={member.userId}>
                <Link className="player-link" to={`/oyuncu?ad=${encodeURIComponent(member.name)}`}>
                  <Avatar name={member.name} version={avatar(member.name)} />
                  {member.name}
                </Link>
                <span>
                  {roleName(member.role)} · {member.points}
                </span>
              </li>
            ))}
          </ul>
        </article>
      )}
    </section>
  )
}

/** A player with no clan: found one, or answer an invitation. */
function Without({ loadedAt, reload }: Props) {
  const invites = useData(getInvites, 'invites', loadedAt)
  const { error, busy, run, clear } = useAction(reload)
  const [name, setName] = useState('')
  const [tag, setTag] = useState('')

  const found = (event: FormEvent) => {
    event.preventDefault()
    void run(() => createClan(name, tag))
  }

  return (
    <section className="clan-none">
      <header className="clan-none-lead">
        <h3>{tr.noClan}</h3>
        <p>{tr.noClanHint}</p>
      </header>
      <Failure message={error || invites.error} onClose={clear} />
      {invites.data && invites.data.length > 0 && (
        <>
          <h3>{tr.invitations}</h3>
          <ul className="rows">
            {invites.data.map((invite) => (
              <li key={invite.id}>
                <span className="invite-clan">
                  <b className="clan-chip">{invite.clanTag}</b>
                  <strong>{invite.clanName}</strong>
                </span>
                <span>
                  <button type="button" disabled={busy} onClick={() => run(() => acceptInvite(Number(invite.id)))}>
                    {tr.accept}
                  </button>{' '}
                  <button type="button" disabled={busy} onClick={() => run(() => removeInvite(Number(invite.id)))}>
                    {tr.decline}
                  </button>
                </span>
              </li>
            ))}
          </ul>
        </>
      )}
      <form className="clan-found" onSubmit={found}>
        <div className="clan-crest" aria-hidden="true">
          {tag.trim().toUpperCase() || '?'}
        </div>
        <h3>{tr.foundClan}</h3>
        <div className="clan-found-fields">
          <label className="short">
            {tr.clanTag}
            <input value={tag} maxLength={5} onChange={(event) => setTag(event.target.value)} required />
          </label>
          <label>
            {tr.clanName}
            <input value={name} maxLength={32} onChange={(event) => setName(event.target.value)} required />
          </label>
        </div>
        <p className="clan-found-hint">{tr.clanFoundHint}</p>
        <button type="submit" disabled={busy}>
          {tr.foundClan}
        </button>
      </form>
    </section>
  )
}

function General({ clan, reload }: { clan: ClanDetails; reload: () => Promise<void> }) {
  const { error, busy, run, clear } = useAction(reload)
  const [text, setText] = useState<string>()
  const role = Number(clan.role)
  const leader = role === ClanRole.Leader

  return (
    <>
      <Failure message={error} onClose={clear} />
      {role >= ClanRole.Officer ? (
        <form
          onSubmit={(event) => {
            event.preventDefault()
            void run(() => describeClan(text ?? clan.description))
          }}
        >
          <label>
            {tr.clanAbout}
            <textarea
              value={text ?? clan.description}
              maxLength={500}
              rows={4}
              onChange={(event) => setText(event.target.value)}
            />
          </label>
          <button type="submit" disabled={busy}>
            {tr.save}
          </button>
        </form>
      ) : (
        clan.description ? <p className="clan-about">{clan.description}</p> : <Empty text={tr.noClanAbout} />
      )}
      <div className="clan-danger">
        {leader && <p>{tr.leaderHint}</p>}
        {leader ? (
          <button
            type="button"
            className="danger"
            disabled={busy}
            onClick={() => void confirm(tr.confirmDisband).then((yes) => yes && run(() => disbandClan()))}
          >
            {tr.disband}
          </button>
        ) : (
          <button
            type="button"
            className="danger"
            disabled={busy}
            onClick={() => void confirm(tr.confirmLeave).then((yes) => yes && run(() => leaveClan()))}
          >
            {tr.leaveClan}
          </button>
        )}
      </div>
    </>
  )
}

function Members({ clan, loadedAt, reload }: { clan: ClanDetails; loadedAt: number | undefined; reload: () => Promise<void> }) {
  const avatar = useAvatars(loadedAt)
  const { error, busy, run, clear } = useAction(reload)
  const [player, setPlayer] = useState('')
  const me = Number(clan.role)

  return (
    <>
      <Failure message={error} onClose={clear} />
      <div className="scroll">
        <table>
          <thead>
            <tr>
              <th>{tr.player}</th>
              <th>{tr.clanRole}</th>
              <th>{tr.points}</th>
              <th>{tr.villages}</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {clan.members.map((member) => {
              const role = Number(member.role)
              return (
                <tr key={member.userId}>
                  <td>
                    <Link className="player-link" to={`/oyuncu?ad=${encodeURIComponent(member.name)}`}>
                      <Avatar name={member.name} version={avatar(member.name)} />
                      {member.name}
                    </Link>
                  </td>
                  <td>{roleName(role)}</td>
                  <td>{member.points}</td>
                  <td>{member.villages}</td>
                  <td>
                    {me === ClanRole.Leader && role !== ClanRole.Leader && (
                      <>
                        <button
                          type="button"
                          disabled={busy}
                          onClick={() =>
                            run(() => setRole(member.userId, role === ClanRole.Officer ? ClanRole.Member : ClanRole.Officer))
                          }
                        >
                          {role === ClanRole.Officer ? tr.demote : tr.promote}
                        </button>{' '}
                        <button
                          type="button"
                          disabled={busy}
                          onClick={() => void confirm(tr.confirmTransfer).then((yes) => yes && run(() => transferClan(member.userId)))}
                        >
                          {tr.transfer}
                        </button>{' '}
                      </>
                    )}
                    {me > role && (
                      <button type="button" disabled={busy} onClick={() => run(() => kickMember(member.userId))}>
                        {tr.kick}
                      </button>
                    )}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>
      {me >= ClanRole.Officer && (
        <>
          <h3>{tr.invitePlayer}</h3>
          <form
            className="clan-invite"
            onSubmit={(event) => {
              event.preventDefault()
              void run(() => inviteToClan(player).then(() => setPlayer('')))
            }}
          >
            <PlayerInput hideLabel label={tr.player} value={player} onChange={setPlayer} />
            <button type="submit" disabled={busy}>
              {tr.invite}
            </button>
          </form>
          {clan.invites.length > 0 && (
            <>
            <h3>{tr.sentInvitations}</h3>
            <ul className="rows">
              {clan.invites.map((invite) => (
                <li key={invite.id}>
                  <span className="invite-sent">
                    <Link className="player-link" to={`/oyuncu?ad=${encodeURIComponent(invite.player)}`}>
                      <Avatar name={invite.player} version={avatar(invite.player)} />
                      {invite.player}
                    </Link>
                    <small>{new Date(invite.expiresAt).toLocaleDateString()}</small>
                  </span>
                  <button type="button" disabled={busy} onClick={() => run(() => removeInvite(Number(invite.id)))}>
                    {tr.withdraw}
                  </button>
                </li>
              ))}
            </ul>
            </>
          )}
        </>
      )}
    </>
  )
}

function Relations({ clan, loadedAt, reload }: { clan: ClanDetails; loadedAt: number | undefined; reload: () => Promise<void> }) {
  const { error, busy, run, clear } = useAction(reload)
  const clans = useData(getClanRankings, 'clan-rankings', loadedAt)
  const [other, setOther] = useState('')
  const canManage = Number(clan.role) >= ClanRole.Officer
  const choices = clans.data?.filter((c) => c.id !== clan.id) ?? []

  const ally = (relation: ClanDetails['relations'][number]) => Number(relation.kind) === Diplomacy.Ally
  const groups: [string, ClanDetails['relations']][] = [
    [tr.allies, clan.relations.filter((r) => ally(r) && !r.pending)],
    [tr.enemies, clan.relations.filter((r) => !ally(r))],
    [tr.invitations, clan.relations.filter((r) => ally(r) && r.pending)],
  ]

  const row = (relation: ClanDetails['relations'][number]) => (
    <li key={relation.clanId}>
      <span className="invite-clan">
        <b className="clan-chip">{relation.tag}</b>
        <Link to={`/klan?klan=${relation.clanId}`}>
          <strong>{relation.name}</strong>
        </Link>
        {ally(relation) && relation.pending && (
          <small className="relation-note">{relation.incoming ? tr.allyProposedToYou : tr.allyProposed}</small>
        )}
      </span>
      {canManage && (
        <span className="relation-actions">
          {ally(relation) && relation.pending && relation.incoming && (
            <button type="button" disabled={busy} onClick={() => run(() => acceptAlliance(relation.clanId))}>
              {tr.accept}
            </button>
          )}
          <button type="button" disabled={busy} onClick={() => run(() => setRelation(relation.clanId, null))}>
            {ally(relation) ? (relation.pending ? (relation.incoming ? tr.decline : tr.withdraw) : tr.endAlliance) : tr.endEnmity}
          </button>
        </span>
      )}
    </li>
  )

  return (
    <>
      <Failure message={error || clans.error} onClose={clear} />
      {clan.relations.length === 0 ? (
        <Empty text={tr.noRelations} />
      ) : (
        groups.map(
          ([title, list]) =>
            list.length > 0 && (
              <Fragment key={title}>
                <h3>{title}</h3>
                <ul className="rows">{list.map(row)}</ul>
              </Fragment>
            ),
        )
      )}
      {canManage && (
        <>
          <h3>{tr.newRelation}</h3>
          <label>
            {tr.clan}
            <select value={other} onChange={(event) => setOther(event.target.value)}>
              <option value="">—</option>
              {choices.map((c) => (
                <option key={c.id} value={c.id}>
                  [{c.tag}] {c.name}
                </option>
              ))}
            </select>
          </label>
          <p>
            <button type="button" disabled={busy || !other} onClick={() => run(() => setRelation(other, Diplomacy.Ally))}>
              {tr.proposeAlliance}
            </button>{' '}
            <button type="button" disabled={busy || !other} onClick={() => run(() => setRelation(other, Diplomacy.Enemy))}>
              {tr.declareEnemy}
            </button>
          </p>
          <div className="hint-card quiet">
            <p>{tr.relationHint}</p>
          </div>
        </>
      )}
    </>
  )
}

function Chat({ clan, loadedAt, reload }: { clan: ClanDetails; loadedAt: number | undefined; reload: () => Promise<void> }) {
  const chat = useData(getChat, `chat-${clan.id}`, loadedAt)
  const { error, busy, run, clear } = useAction(reload)
  const [text, setText] = useState('')
  const end = useRef<HTMLDivElement>(null)
  const state = chat.data
  const avatar = useAvatars(loadedAt)
  const count = state?.lines.length ?? 0

  useEffect(() => {
    end.current?.scrollIntoView({ block: 'end' })
  }, [count])

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (text.trim()) void run(() => say(text).then(() => setText('')))
  }

  return (
    <>
      <Failure message={error || chat.error} onClose={clear} />
      {state?.pinned && (
        <p className="chat-pinned">
          <b>{tr.announcement}:</b> {state.pinned.text}
        </p>
      )}
      <div className="chat" role="log" aria-label={tr.chat}>
        {state && state.lines.length === 0 && <p>{tr.chatEmpty}</p>}
        {state?.lines.map((line) => (
          <div key={line.id} className={line.mine ? 'chat-line mine' : 'chat-line'}>
            <small>
              <Avatar name={line.author ?? '?'} version={avatar(line.author)} />
              {line.author ?? '?'} · {new Date(line.at).toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' })}
            </small>
            <span className="chat-text">{line.text}</span>
            {(line.mine || state.moderator) && (
              <button type="button" className="link" disabled={busy} onClick={() => run(() => deleteChatLine(Number(line.id)))}>
                {tr.delete}
              </button>
            )}
            {state.moderator && (
              <button
                type="button"
                className="link"
                disabled={busy}
                onClick={() => run(() => pinChatLine(line.pinned ? null : Number(line.id)))}
              >
                {line.pinned ? tr.unpin : tr.pin}
              </button>
            )}
          </div>
        ))}
        <div ref={end} />
      </div>
      <form className="chat-form" onSubmit={submit}>
        <input
          value={text}
          maxLength={500}
          placeholder={tr.chatPlaceholder}
          aria-label={tr.chatPlaceholder}
          onChange={(event) => setText(event.target.value)}
        />
        <button type="submit" disabled={busy || !text.trim()}>
          {tr.send}
        </button>
      </form>
    </>
  )
}

export default function Clan({ loadedAt, reload }: Props) {
  const shown = useSearchParams()[0].get('klan')
  const mine = useData(getMyClan, 'my-clan', loadedAt)
  const [tab, setTab] = useState<Tab>('general')
  const clan = mine.data

  if (shown && shown !== clan?.id) return <Profile id={shown} loadedAt={loadedAt} />
  if (mine.error) return <Failure message={mine.error} />
  if (clan === undefined) return <p>{tr.loading}</p>
  if (clan === null) return <Without loadedAt={loadedAt} reload={reload} />

  const tabs: [Tab, string][] = [
    ['general', tr.clanGeneral],
    ['members', tr.members],
    ['diplomacy', tr.diplomacy],
    ['chat', tr.chat],
  ]

  return (
    <section>
      <Banner name={clan.name} tag={clan.tag} rank={clan.rank} points={clan.points} members={clan.members.length} />
      <div className="subtabs">
        {tabs.map(([value, label]) => (
          <button key={value} type="button" aria-pressed={tab === value} onClick={() => setTab(value)}>
            {label}
            {value === 'chat' && Number(clan.unreadChat) > 0 && <b> ({clan.unreadChat})</b>}
          </button>
        ))}
      </div>
      {tab === 'general' && <General clan={clan} reload={reload} />}
      {tab === 'members' && <Members clan={clan} loadedAt={loadedAt} reload={reload} />}
      {tab === 'diplomacy' && <Relations clan={clan} loadedAt={loadedAt} reload={reload} />}
      {tab === 'chat' && <Chat clan={clan} loadedAt={loadedAt} reload={reload} />}
    </section>
  )
}
