import { tr } from './i18n/tr'
import { loadTurnstile } from './turnstileScript'

let pending: Promise<string> | undefined

/**
 * Puts Cloudflare's box in the middle of the screen and resolves to its answer. Calls made while it is
 * open share it, so a burst of refused requests asks once.
 */
export function askForProof(siteKey: string): Promise<string> {
  pending ??= new Promise<string>((resolve, reject) => {
    const dialog = document.createElement('dialog')
    dialog.className = 'confirm challenge'
    const text = document.createElement('p')
    text.textContent = tr.challenge
    const box = document.createElement('div')
    dialog.append(text, box)
    // The window behind closes on Escape too; and there is nothing to cancel to: the action waits on this.
    dialog.addEventListener('cancel', (event) => event.preventDefault())
    dialog.addEventListener('keydown', (event) => event.stopPropagation())
    document.body.append(dialog)
    dialog.showModal()

    const done = (finish: () => void) => {
      dialog.close()
      dialog.remove()
      finish()
    }

    loadTurnstile().then(
      () =>
        window.turnstile?.render(box, {
          sitekey: siteKey,
          callback: (token) => done(() => resolve(token)),
          'expired-callback': () => {},
          'error-callback': () => {},
        }),
      () => done(() => reject(new Error('Turnstile could not be loaded'))),
    )
  }).finally(() => {
    pending = undefined
  })

  return pending
}
