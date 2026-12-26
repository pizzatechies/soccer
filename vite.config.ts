import { defineConfig } from 'vitest/config';
import pkg from './package.json' with { type: 'json' };

// Relative paths, so the same build works inside the Android app, on GitHub Pages and from a folder.
export default defineConfig({
  base: './',
  // TEST_ADS=1 is for test builds only: it lets LevelPlay's demo keys show test ads (src/game/adkeys.ts).
  define: { __APP_VERSION__: JSON.stringify(pkg.version), __TEST_ADS__: JSON.stringify(process.env.TEST_ADS === '1') },
  build: { outDir: 'dist', target: 'es2022', chunkSizeWarningLimit: 1500 },
  test: { include: ['src/**/*.test.ts'] },
});
