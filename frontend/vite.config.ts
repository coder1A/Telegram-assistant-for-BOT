import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  build: {
    // CSS siqgichi standart backdrop-filter qatorini olib tashlab, faqat -webkit- variantini qoldiradi
    cssMinify: false,
  },
  server: {
    port: 5173,
    // API so'rovlari to'g'ridan-to'g'ri localhost:8000 ga boradi (src/lib/api.ts);
    // proxy faqat nisbiy /api/files/... havolalari uchun kerak.
    proxy: { '/api': 'http://localhost:8000' },
  },
});
