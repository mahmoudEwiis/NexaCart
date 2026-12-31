import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Popover } from 'primeng/popover';
import { Skeleton } from 'primeng/skeleton';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { StoreNavigation } from '../store-navigation';

/** A button that shows the categories, and the ones below them. */
@Component({
  selector: 'app-category-menu',
  imports: [ButtonDirective, LoadError, Popover, RouterLink, Skeleton],
  templateUrl: './category-menu.html',
  styleUrl: './category-menu.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(focusout)': 'closeOutside($event)',
    '(keydown.escape)': 'closeWithKeyboard()',
  },
})
export class CategoryMenu {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly popover = viewChild.required(Popover);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly navigation = inject(StoreNavigation);

  protected readonly open = signal(false);

  /** PrimeNG calls it a modal dialog, but the rest of the page can still be used. */
  protected readonly attributes = computed(() => ({
    root: {
      id: 'category-menu',
      role: 'group',
      'aria-modal': null,
      'aria-label': this.t('store.categories'),
    },
  }));

  protected toggle(event: Event): void {
    this.navigation.loadCategories();
    this.popover().toggle(event);
  }

  protected close(): void {
    this.popover().hide();
  }

  protected closeOutside(event: FocusEvent): void {
    // Without a next element, the visitor clicked on something that takes no focus.
    if (event.relatedTarget && !this.host.contains(event.relatedTarget as Node)) {
      this.close();
    }
  }

  protected closeWithKeyboard(): void {
    if (this.open()) {
      this.close();
      this.host.querySelector('button')?.focus();
    }
  }
}
