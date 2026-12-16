import { tr } from './i18n/tr'

/** Asks in the game's own window instead of the browser's. Resolves to false on cancel and on Escape. */
export function confirm(message: string): Promise<boolean> {
  const dialog = document.createElement('dialog')
  dialog.className = 'confirm'
  const text = document.createElement('p')
  text.textContent = message
  const form = document.createElement('form')
  form.method = 'dialog'
  const button = (label: string, value: string, className: string) => {
    const element = document.createElement('button')
    element.textContent = label
    element.value = value
    element.className = className
    return element
  }
  const cancel = button(tr.mailCancel, '', '')
  cancel.autofocus = true
  form.append(cancel, button(tr.confirmOk, 'ok', 'primary'))
  dialog.append(text, form)
  // The window behind closes on Escape too; this press is only for the question.
  dialog.addEventListener('keydown', (event) => event.stopPropagation())
  document.body.append(dialog)
  dialog.showModal()

  return new Promise((resolve) =>
    dialog.addEventListener('close', () => {
      dialog.remove()
      resolve(dialog.returnValue === 'ok')
    }),
  )
}
