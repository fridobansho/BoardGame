const CACHE_NAME = 'boardgame-v6';

const PRECACHE_ASSETS = [
  './',
  './index.html',
  './manifest.json',
  './icon.svg',
  './css/style.css',
  './css/themes.css',
  './css/layout.css',
  './css/modals.css',
  './css/games.css',
  './js/app.js',
  './js/client-utils.js',
  './js/game-registry.js',
  './js/renderers.js',
  './js/audio-fx.js',
  './js/stats.js',
  './js/qr.js',
  './js/offline-engine.js',
  './js/offline-dictionaries.js',
  './js/games/shared.js',
  './js/games/connect4.js',
  './js/games/tictactoe.js',
  './js/games/hex.js',
  './js/games/chomp.js',
  './js/games/othello.js',
  './js/games/checkers.js',
  './js/games/mancala.js',
  './js/games/scrabble.js',
  './js/games/sudoku.js',
  './js/games/wordle.js',
  './js/games/minesweeper.js'
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME)
      .then((cache) => cache.addAll(PRECACHE_ASSETS))
      .catch(() => {})
      .then(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== CACHE_NAME).map((k) => caches.delete(k)))
    )
  );
  self.clients.claim();
});

self.addEventListener('fetch', (event) => {
  const url = new URL(event.request.url);
  if (url.origin !== self.location.origin || event.request.method !== 'GET' || url.pathname.startsWith('/api/') || url.pathname.startsWith('/gamehub')) {
    return;
  }

  event.respondWith(
    fetch(event.request)
      .then((response) => {
        if (response && response.status === 200 && response.type === 'basic') {
          const clone = response.clone();
          caches.open(CACHE_NAME).then((cache) => cache.put(event.request, clone));
        }
        return response;
      })
      .catch(() => caches.match(event.request, { ignoreSearch: true }).then((cached) => {
        if (cached) return cached;
        if (event.request.mode === 'navigate') {
          return caches.match('./index.html', { ignoreSearch: true }) || caches.match('./');
        }
        return undefined;
      }))
  );
});
