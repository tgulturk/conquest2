import { useEffect, type ReactNode, useRef } from 'react'
import { tr } from './i18n/tr'

interface Props {
  title?: string
  /** A wide screen, such as the map. */
  wide?: boolean
  /** A thin window, for a short list. */
  narrow?: boolean
  /** Tabs under the title, which stay in place while the content scrolls. */
  menu?: ReactNode
  /** Shows a button that leads back to where the window was opened from. */
  onBack?: () => void
  onClose: () => void
  children: ReactNode
}

/** A window in the middle of the screen over the village, in the style of the drawers. */
export default function Popup({ title, wide, narrow, menu, onBack, onClose, children }: Props) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  // A tap on a touch screen sends its click after it has opened the window, and that click lands on the backdrop.
  // So the backdrop only closes for a press that also started on it.
  const pressed = useRef(false)

  return (
    <div
      className="pop-back"
      onPointerDown={(event) => {
        pressed.current = event.target === event.currentTarget
      }}
      onClick={(event) => {
        if (pressed.current && event.target === event.currentTarget) onClose()
      }}
    >
      <div
        className={wide ? 'pop wide' : narrow ? 'pop narrow' : 'pop'}
        role="dialog"
        aria-modal="true"
        aria-label={title}
        onClick={(event) => event.stopPropagation()}
      >
        <header className="pop-head">
          {onBack && (
            <button type="button" className="pop-back-button" aria-label={tr.back} onClick={onBack}>
              ‹
            </button>
          )}
          {title && <h2 className="pop-title">{title}</h2>}
          <button type="button" className="pop-close" aria-label={tr.close} onClick={onClose}>
            ×
          </button>
        </header>
        {menu}
        <div className="pop-body">{children}</div>
      </div>
    </div>
  )
}
