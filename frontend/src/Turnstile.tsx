import { forwardRef, useEffect, useImperativeHandle, useRef } from 'react'
import { loadTurnstile } from './turnstileScript'

export interface TurnstileHandle {
  reset: () => void
}

/** Cloudflare's "are you human" box. Calls onToken with the answer, or with '' once it no longer holds. */
const Turnstile = forwardRef<TurnstileHandle, { siteKey: string; onToken: (token: string) => void }>(
  ({ siteKey, onToken }, ref) => {
    const box = useRef<HTMLDivElement>(null)
    const id = useRef<string>(undefined)
    const callback = useRef(onToken)
    useEffect(() => {
      callback.current = onToken
    })

    useImperativeHandle(ref, () => ({
      reset: () => {
        callback.current('')
        if (id.current !== undefined) window.turnstile?.reset(id.current)
      },
    }))

    useEffect(() => {
      let cancelled = false
      loadTurnstile().then(
        () => {
          if (cancelled || !box.current || !window.turnstile) return
          id.current = window.turnstile.render(box.current, {
            sitekey: siteKey,
            callback: (token) => callback.current(token),
            'expired-callback': () => callback.current(''),
            'error-callback': () => callback.current(''),
          })
        },
        () => {},
      )

      return () => {
        cancelled = true
        if (id.current !== undefined) window.turnstile?.remove(id.current)
        id.current = undefined
      }
    }, [siteKey])

    return <div ref={box} />
  },
)

export default Turnstile
