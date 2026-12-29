import { defineConfig } from 'vite';

export default defineConfig({
  // The server serves the finished page from its wwwroot folder.
  build: { outDir: '../server/wwwroot', emptyOutDir: true },
  // While developing, Vite serves the page and passes the game connection on to the server.
  server: { port: 5173, proxy: { '/games': 'http://localhost:3000', '/highscores': 'http://localhost:3000', '/ws': { target: 'http://localhost:3000', ws: true, changeOrigin: false } } },
});
