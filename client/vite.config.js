import { defineConfig } from 'vite';

export default defineConfig({
  // The server serves the finished page from its wwwroot folder.
  build: { outDir: '../server/wwwroot', emptyOutDir: true, rolldownOptions: { input: ['index.html', 'statistics.html'] } },
  // While developing, Vite serves the page and passes the game connection on to the server.
  server: { port: 5173, proxy: Object.fromEntries(['/games', '/highscores', '/heroes', '/account', '/login', '/ws'].map((path) => [path, { target: 'http://localhost:3000', ws: path === '/ws', changeOrigin: false }])) },
});
