import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/** PrimeNG's Aura theme in the store's green. The same green is --brand in styles.scss. */
export const NexaCartPreset = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#eef7f4',
      100: '#d5ebe4',
      200: '#add8cb',
      300: '#7dbfac',
      400: '#4c9f89',
      500: '#0b5d4b',
      600: '#095343',
      700: '#07493b',
      800: '#063a2f',
      900: '#052e26',
      950: '#021a15',
    },
  },
  components: {
    button: {
      colorScheme: {
        light: {
          // The same red as --danger. Aura's is too light to read on white.
          root: {
            danger: {
              background: '#a3291f',
              hoverBackground: '#8a2119',
              activeBackground: '#721a13',
              borderColor: '#a3291f',
              hoverBorderColor: '#8a2119',
              activeBorderColor: '#721a13',
            },
          },
          text: {
            danger: { color: '#a3291f' },
            // The same as --ink-soft. Aura's is too light on the background of the page.
            secondary: { color: '#55645e' },
          },
        },
      },
    },
  },
});
