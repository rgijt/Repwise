// In development, always fetch from the network and do not enable offline support.
// This is because caching would make development more difficult (changes would not
// be reflected on the first load after each change).
self.addEventListener('fetch', () => { });

// The update banner (js/sw-update.js) asks a waiting worker to take over. Without this,
// a rebuilt development worker never activates and the banner stays on screen.
self.addEventListener('message', event => { if (event.data === 'SKIP_WAITING') self.skipWaiting(); });
