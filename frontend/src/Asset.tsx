import { useState, type ReactNode } from 'react'
import type { Picture } from './assets'
import { pictureSrc } from './quality'

interface Props {
  picture: Picture
  className?: string
  /** A drawing to show inside the placeholder, so that the slot can still be told apart. */
  children?: ReactNode
}

/** A slot for a picture: the placeholder until the file loads. All of it is decoration. */
export default function Asset({ picture, className = '', children }: Props) {
  const [state, setState] = useState<'loading' | 'loaded' | 'missing'>('loading')
  const { size } = picture
  const src = pictureSrc(picture.src)

  return (
    <span className={`asset ${state} ${className}`} aria-hidden="true" title={state === 'loaded' ? undefined : `${src} · ${size}`}>
      {state !== 'loaded' && (
        <span className="placeholder">
          {children}
          <span className="file">
            {src}
            <br />
            {size}
          </span>
        </span>
      )}
      {state !== 'missing' && <img src={src} alt="" onLoad={() => setState('loaded')} onError={() => setState('missing')} />}
    </span>
  )
}
