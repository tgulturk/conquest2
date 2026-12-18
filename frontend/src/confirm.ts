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

/**
 * Asks for a few words in the game's own window, such as the reason for a ban. Resolves to the text (which may be
 * empty) on confirm, and to null on cancel and on Escape.
 */
export function askText(message: string, placeholder: string): Promise<string | null> {
  const dialog = document.createElement('dialog')
  dialog.className = 'confirm'
  const text = document.createElement('p')
  text.textContent = message
  const field = document.createElement('input')
  field.className = 'confirm-input'
  field.placeholder = placeholder
  field.setAttribute('aria-label', placeholder)
  field.maxLength = 200
  const form = document.createElement('form')
  form.method = 'dialog'
  const button = (label: string, value: string, className: string) => {
    const element = document.createElement('button')
    element.textContent = label
    element.value = value
    element.className = className
    return element
  }
  form.append(button(tr.mailCancel, '', ''), button(tr.confirmOk, 'ok', 'primary'))
  dialog.append(text, field, form)
  dialog.addEventListener('keydown', (event) => event.stopPropagation())
  // Enter in the field answers the question instead of reaching for the cancel button.
  field.addEventListener('keydown', (event) => {
    if (event.key === 'Enter') {
      event.preventDefault()
      dialog.close('ok')
    }
  })
  document.body.append(dialog)
  dialog.showModal()
  field.focus()

  return new Promise((resolve) =>
    dialog.addEventListener('close', () => {
      dialog.remove()
      resolve(dialog.returnValue === 'ok' ? field.value.trim() : null)
    }),
  )
}
