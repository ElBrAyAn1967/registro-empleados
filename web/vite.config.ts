import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    // La pantalla y la API comparten dirección, así que la API no necesita abrirse a otros sitios (CORS).
    proxy: { '/api': 'http://localhost:5080' },
  },
});
