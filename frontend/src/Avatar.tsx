import { avatarUrl } from './api/client'

interface Props {
  name: string
  /** Null or missing when the player has no picture. */
  version: number | string | null | undefined
  large?: boolean
}

/** A player's picture, or the first letter of their name. */
export default function Avatar({ name, version, large }: Props) {
  const className = large ? 'avatar large' : 'avatar'
  return version != null ? (
    <img className={className} src={avatarUrl(name, version)} alt="" loading="lazy" />
  ) : (
    <span className={className} aria-hidden="true">
      {name.charAt(0).toLocaleUpperCase('tr-TR')}
    </span>
  )
}
