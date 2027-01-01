import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    // The first test of a file also loads its pages, which takes a while when all files run at once.
    testTimeout: 15_000,
  },
});
