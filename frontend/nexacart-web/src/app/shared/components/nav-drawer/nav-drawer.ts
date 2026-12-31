import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Drawer } from 'primeng/drawer';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Brand } from '../brand/brand';

/** The width where all layouts show their navigation inline. Keep it equal to the media queries in their styles. */
const WIDE_SCREEN = '(min-width: 64rem)';

/** Navigation for narrow screens. */
@Component({
  selector: 'app-nav-drawer',
  imports: [Brand, Drawer],
  templateUrl: './nav-drawer.html',
  styleUrl: './nav-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavDrawer {
  private readonly document = inject(DOCUMENT);
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private opener: HTMLElement | null = null;

  protected readonly visible = signal(false);
  /** The side where lines start. */
  protected readonly position = computed(() => (this.i18n.language() === 'ar' ? 'right' : 'left'));

  /** PrimeNG doesn't say that it is a dialog. */
  protected readonly attributes = computed(() => ({
    root: { role: 'dialog', 'aria-modal': 'true', 'aria-label': this.t('app.mainNavigation') },
  }));

  constructor() {
    // It must not stay open where its button is hidden.
    const wide = this.document.defaultView?.matchMedia?.(WIDE_SCREEN);
    const close = () => this.close();
    wide?.addEventListener('change', close);
    inject(DestroyRef).onDestroy(() => wide?.removeEventListener('change', close));
  }

  open(): void {
    this.opener = this.document.activeElement as HTMLElement | null;
    this.visible.set(true);
  }

  protected close(): void {
    if (this.visible()) {
      this.visible.set(false);
      // PrimeNG leaves the focus in the drawer that is gone.
      this.opener?.focus();
    }
  }

  protected closeOnLink(event: Event): void {
    if ((event.target as Element).closest('a')) {
      this.close();
    }
  }
}
