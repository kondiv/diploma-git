import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    watch: {
      // Включается в Docker (compose.dev.yaml): bind mount на Windows/macOS не доставляет
      // события файловой системы в контейнер, поэтому нужен polling.
      usePolling: process.env.VITE_USE_POLLING === 'true',
    },
  },
});
