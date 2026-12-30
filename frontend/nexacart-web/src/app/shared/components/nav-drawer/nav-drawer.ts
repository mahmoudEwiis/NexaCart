import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  DestroyRef,
  ElementRef,
  inject,
  viewChild,
} from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** The width where the layouts show their navigation inline. Keep it equal to the media queries in their styles. */
const WIDE_SCREEN = '(min-width: 60rem)';

/** Navigation for narrow screens. A modal dialog, so the browser handles focus and Escape. */
@Component({
  selector: 'app-nav-drawer',
  templateUrl: './nav-drawer.html',
  styleUrl: './nav-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(click)': 'closeOnLinkOrBackdrop($event)' },
})
export class NavDrawer {
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    // An open modal keeps the page inert, so it must not stay open where its button is hidden.
    const wide = inject(DOCUMENT).defaultView?.matchMedia?.(WIDE_SCREEN);
    const close = () => this.close();
    wide?.addEventListener('change', close);
    inject(DestroyRef).onDestroy(() => wide?.removeEventListener('change', close));
  }

  open(): void {
    this.dialog().nativeElement.showModal();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected closeOnLinkOrBackdrop(event: Event): void {
    const target = event.target as Element;
    // Clicks on the backdrop are reported on the dialog itself.
    if (target === this.dialog().nativeElement || target.closest('a')) {
      this.close();
    }
  }
}
