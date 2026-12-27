import { defineConfig } from 'vitest/config';
import pkg from './package.json' with { type: 'json' };

// Relative paths, so the same build works inside the Android app, on GitHub Pages and from a folder.
export default defineConfig({
  base: './',
  define: { __APP_VERSION__: JSON.stringify(pkg.version) },
  build: { outDir: 'dist', target: 'es2022', chunkSizeWarningLimit: 1500 },
  test: { include: ['src/**/*.test.ts'] },
});
