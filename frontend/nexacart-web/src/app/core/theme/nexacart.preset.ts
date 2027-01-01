import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

/** PrimeNG's Aura theme in the look of the store. The colors are the same as the variables in styles.scss. */
export const NexaCartPreset = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#ecefff',
      100: '#dbe0ff',
      200: '#bcc5ff',
      300: '#929fff',
      400: '#6475ff',
      500: '#2340f0',
      600: '#1d36d0',
      700: '#1a30b8',
      800: '#17278f',
      900: '#141f6b',
      950: '#0c1240',
    },
    focusRing: { width: '3px', style: 'solid', color: '#2340f0', offset: '2px' },
    formField: {
      paddingX: '1rem',
      paddingY: '0.6875rem',
      borderRadius: '0.75rem',
    },
    list: {
      padding: '0.375rem',
      option: { padding: '0.625rem 0.75rem', borderRadius: '0.5rem' },
    },
    overlay: {
      select: { borderRadius: '0.875rem' },
      popover: { borderRadius: '0.875rem' },
      modal: { borderRadius: '1.5rem', padding: '1.5rem' },
    },
    colorScheme: {
      light: {
        text: { color: '#10131a', hoverColor: '#10131a', mutedColor: '#5a6272' },
        formField: {
          color: '#10131a',
          // Dark enough to show where a field is.
          borderColor: '#868e9f',
          hoverBorderColor: '#5a6272',
          focusBorderColor: '#2340f0',
          invalidBorderColor: '#b0330f',
          placeholderColor: '#5a6272',
          invalidPlaceholderColor: '#5a6272',
          iconColor: '#5a6272',
          shadow: 'none',
        },
        list: {
          option: {
            color: '#10131a',
            focusBackground: '#f3f4f8',
            focusColor: '#10131a',
            selectedBackground: '#ecefff',
            selectedFocusBackground: '#dbe0ff',
            selectedColor: '#1a30b8',
            selectedFocusColor: '#1a30b8',
          },
        },
      },
    },
  },
  components: {
    accordion: {
      header: {
        color: '{text.color}',
        padding: '1rem 0',
        borderRadius: '0.5rem',
        first: { topBorderRadius: '0.5rem' },
        last: { bottomBorderRadius: '0.5rem' },
      },
      content: { padding: '0 0 1.25rem' },
    },
    avatar: {
      root: { width: '2.75rem', height: '2.75rem', fontSize: '1.125rem' },
      colorScheme: {
        light: { root: { background: '{primary.50}', color: '{primary.700}' } },
      },
    },
    chip: {
      root: { borderRadius: '1.5rem', paddingX: '1rem' },
      removeIcon: { size: '0.75rem' },
      colorScheme: {
        light: {
          root: { background: '{primary.50}', color: '{primary.700}' },
          removeIcon: { color: '{primary.700}' },
        },
      },
    },
    fileupload: {
      root: {
        background: '#f6f7fb',
        borderColor: '{form.field.border.color}',
        borderRadius: '1rem',
        color: '{text.color}',
      },
      content: { padding: '1rem' },
    },
    galleria: {
      root: { borderWidth: '0', borderRadius: '1.5rem' },
      navButton: {
        background: '#fff',
        hoverBackground: '{primary.50}',
        color: '{text.color}',
        hoverColor: '{primary.700}',
        size: '2.75rem',
        gutter: '0.75rem',
      },
      navIcon: { size: '1rem' },
    },
    inputnumber: {
      button: { width: '2.75rem' },
      colorScheme: {
        light: {
          button: {
            background: '#fff',
            hoverBackground: '{primary.50}',
            activeBackground: '{primary.100}',
            color: '{text.color}',
            hoverColor: '{primary.700}',
            activeColor: '{primary.700}',
          },
        },
      },
    },
    menu: {
      root: { borderRadius: '0.875rem' },
      // High enough for a finger.
      item: { padding: '0.75rem 0.875rem' },
    },
    message: {
      root: { borderRadius: '0.75rem', borderWidth: '0' },
      content: { padding: '0.75rem 1rem', gap: '0.625rem', sm: { padding: '0.5rem 0.75rem' } },
      text: { fontWeight: '500' },
      colorScheme: {
        // The same colors as the variables for messages.
        light: {
          info: { background: '#ecefff', color: '#1a30b8', shadow: 'none' },
          success: { background: '#dff3ea', color: '#0c5c40', shadow: 'none' },
          warn: { background: '#fff0cf', color: '#744a00', shadow: 'none' },
          error: { background: '#ffe1d9', color: '#b0330f', shadow: 'none' },
        },
      },
    },
    paginator: {
      root: { padding: '0', background: 'transparent' },
      navButton: {
        width: '2.75rem',
        height: '2.75rem',
        borderRadius: '0.75rem',
        color: '{text.color}',
        hoverBackground: '{primary.50}',
        hoverColor: '{primary.700}',
        selectedBackground: '{primary.color}',
        selectedColor: '#fff',
      },
    },
    radiobutton: {
      root: { width: '1.375rem', height: '1.375rem' },
      icon: { size: '0.625rem' },
    },
    steps: {
      itemLink: { gap: '0.5rem' },
      itemLabel: { color: '{text.muted.color}', activeColor: '{text.color}', fontWeight: '600' },
      itemNumber: {
        size: '2.25rem',
        background: '#fff',
        activeBackground: '{primary.color}',
        borderColor: '{form.field.border.color}',
        activeBorderColor: '{primary.color}',
        color: '{text.muted.color}',
        activeColor: '#fff',
        fontSize: '1rem',
        fontWeight: '700',
        shadow: 'none',
      },
    },
    slider: {
      track: { size: '4px' },
      handle: {
        width: '1.5rem',
        height: '1.5rem',
        background: '{primary.color}',
        hoverBackground: '{primary.hover.color}',
        content: { width: '0.625rem', height: '0.625rem', shadow: 'none' },
      },
    },
    timeline: {
      event: { minHeight: '4.25rem' },
      vertical: { eventContent: { padding: '0 1rem' } },
      eventConnector: { color: '{form.field.border.color}' },
    },
    tabs: {
      tablist: { background: 'transparent' },
      tab: { padding: '1rem 0.25rem', margin: '0 0 -1px' },
      tabpanel: { background: 'transparent', padding: '1.5rem 0 0' },
      activeBar: { height: '3px' },
    },
    togglebutton: {
      root: { padding: '0.625rem 1rem', borderRadius: '0.75rem', fontWeight: '600' },
      content: { padding: '0', checkedShadow: 'none' },
      colorScheme: {
        light: {
          root: {
            background: '#fff',
            hoverBackground: '{primary.50}',
            checkedBackground: '{primary.50}',
            borderColor: '{form.field.border.color}',
            checkedBorderColor: '{primary.color}',
            color: '{text.color}',
            hoverColor: '{text.color}',
            checkedColor: '{primary.700}',
          },
          content: { checkedBackground: 'transparent' },
        },
      },
    },
    button: {
      root: { label: { fontWeight: '600' } },
      colorScheme: {
        light: {
          root: {
            // The same red as --danger. Aura's is too light to read on white.
            danger: {
              background: '#b0330f',
              hoverBackground: '#942a0c',
              activeBackground: '#7a220a',
              borderColor: '#b0330f',
              hoverBorderColor: '#942a0c',
              activeBorderColor: '#7a220a',
            },
            secondary: {
              background: '#ebedf3',
              hoverBackground: '#dfe2eb',
              activeBackground: '#d3d7e3',
              borderColor: '#ebedf3',
              hoverBorderColor: '#dfe2eb',
              activeBorderColor: '#d3d7e3',
              color: '#10131a',
              hoverColor: '#10131a',
              activeColor: '#10131a',
            },
          },
          outlined: {
            danger: { color: '#b0330f', borderColor: '#e3a393' },
          },
          text: {
            danger: { color: '#b0330f' },
            // The same as --ink-soft. Aura's is too light on the background of the page.
            secondary: { color: '#5a6272' },
          },
        },
      },
    },
    badge: {
      root: { minWidth: '1.25rem', height: '1.25rem', padding: '0 0.25rem', fontSize: '0.75rem' },
      colorScheme: {
        // White is too hard to read on this.
        light: { primary: { background: '#ff6b42', color: '#10131a' } },
      },
    },
    datatable: {
      headerCell: {
        background: 'transparent',
        color: '{text.muted.color}',
        borderColor: '#e4e6ed',
        padding: '0.75rem 0.875rem',
      },
      columnTitle: { fontWeight: '600' },
      row: { background: 'transparent', color: '{text.color}' },
      bodyCell: { borderColor: '#e4e6ed', padding: '0.875rem' },
    },
    datepicker: {
      panel: { borderRadius: '1rem', padding: '0.875rem' },
      // As wide as a finger needs.
      date: { width: '2.5rem', height: '2.5rem' },
      dropdown: { width: '3.25rem' },
      weekDay: { color: '{text.muted.color}' },
      colorScheme: {
        light: { today: { background: '#ecefff', color: '#1a30b8' } },
      },
    },
    drawer: {
      root: { borderColor: 'transparent' },
      header: { padding: '1rem 1.25rem' },
      content: { padding: '0 0.75rem 1.25rem' },
    },
    skeleton: {
      colorScheme: { light: { root: { background: '#ebedf3' } } },
    },
    tag: {
      root: { fontSize: '0.8125rem', fontWeight: '600', padding: '0.25rem 0.625rem' },
      colorScheme: {
        // The same colors as the variables for messages.
        light: {
          // For offers.
          primary: { background: '#ff6b42', color: '#10131a' },
          secondary: { background: '#ebedf3', color: '#10131a' },
          success: { background: '#dff3ea', color: '#0c5c40' },
          info: { background: '#ecefff', color: '#1a30b8' },
          warn: { background: '#fff0cf', color: '#744a00' },
          danger: { background: '#ffe1d9', color: '#b0330f' },
        },
      },
    },
    checkbox: {
      root: { width: '1.375rem', height: '1.375rem', borderRadius: '0.4375rem' },
    },
    toggleswitch: {
      root: { width: '2.75rem' },
      colorScheme: {
        // Dark enough to see that it is off.
        light: {
          root: { background: '{form.field.border.color}', hoverBackground: '{text.muted.color}' },
        },
      },
    },
    toast: {
      root: { width: '24rem', borderRadius: '1rem', borderWidth: '0', transitionDuration: '0.2s' },
    },
  },
});
