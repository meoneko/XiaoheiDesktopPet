import { defineConfig } from 'vite';

export default defineConfig({
  base: './',
  build: {
    // The polyfill is an inline script, which the Content Security Policy refuses.
    modulePreload: { polyfill: false },
  },
});
