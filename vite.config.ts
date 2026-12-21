import { defineConfig } from 'vitest/config';

// Relative paths, so the same build works inside the Android app, on GitHub Pages and from a folder.
export default defineConfig({
  base: './',
  build: { outDir: 'dist', target: 'es2022', chunkSizeWarningLimit: 1500 },
  test: { include: ['src/**/*.test.ts'] },
});
