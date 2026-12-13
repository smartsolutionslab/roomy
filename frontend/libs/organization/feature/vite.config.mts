/// <reference types='vitest' />
import { defineConfig } from 'vite';
import angular from '@analogjs/vite-plugin-angular';

export default defineConfig(() => ({
  resolve: {
    tsconfigPaths: true,
  },
  root: import.meta.dirname,
  cacheDir: '../../../../node_modules/.vite/libs/organization/feature',
  plugins: [angular({ tsconfig: 'tsconfig.spec.json' })],
  // Uncomment this if you are using workers.
  // worker: {
  //  plugins: [],
  // },
  test: {
    name: 'organization-feature',
    watch: false,
    globals: true,
    environment: 'jsdom',
    // Nx runs several test targets side by side; a quarter of the cores each keeps them from
    // oversubscribing the CPU, which pushed the cold first test of a spec file past the timeout.
    maxWorkers: '25%',
    include: ['{src,tests}/**/*.{test,spec}.{js,mjs,cjs,ts,mts,cts,jsx,tsx}'],
    setupFiles: ['src/test-setup.ts'],
    reporters: ['default'],
    coverage: {
      reportsDirectory: '../../../../coverage/libs/organization/feature',
      provider: 'v8' as const,
    },
  },
}));
