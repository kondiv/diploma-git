import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

// Куда dev-сервер проксирует `/api`: gateway локального стенда. В Docker (compose.dev.yaml) — `http://gateway:8080`.
const apiProxyTarget = process.env.API_PROXY_TARGET ?? 'http://localhost:8080';

const apiProxy = {
  '/api': { target: apiProxyTarget, changeOrigin: true },
};

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    // Запросы к API идут с того же origin, поэтому CORS в gateway не требуется.
    proxy: apiProxy,
    watch: {
      // Включается в Docker (compose.dev.yaml): bind mount на Windows/macOS не доставляет
      // события файловой системы в контейнер, поэтому нужен polling.
      usePolling: process.env.VITE_USE_POLLING === 'true',
    },
  },
  preview: {
    proxy: apiProxy,
  },
});
