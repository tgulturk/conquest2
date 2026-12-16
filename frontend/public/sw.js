// Shows the game's push notifications. It caches nothing and touches no other request.
self.addEventListener('push', (event) => {
  let data = {}
  try {
    data = event.data?.json() ?? {}
  } catch {
    // A notification must be shown for every push, readable or not.
  }
  event.waitUntil(
    self.registration.showNotification(data.title || 'Conquest', {
      body: data.body || '',
      tag: data.tag,
      renotify: Boolean(data.tag),
      icon: '/assets/logo-small.webp',
    }),
  )
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windows) => {
      const open = windows.find((client) => !new URL(client.url).pathname.startsWith('/catalkopru'))
      return open ? open.focus() : self.clients.openWindow('/')
    }),
  )
})
