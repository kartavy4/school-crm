import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
    // Ant Design/jsdom suites are memory intensive; bound concurrency without relaxing timeouts.
    maxWorkers: 2,
  },
});
