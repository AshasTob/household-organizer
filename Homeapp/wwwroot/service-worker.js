// Minimal pass-through service worker — required for "Add to home screen" on most platforms.
// We deliberately do NOT cache the app shell because Blazor Server depends on a live SignalR connection.
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));
self.addEventListener('fetch', () => { /* network-first by default */ });
