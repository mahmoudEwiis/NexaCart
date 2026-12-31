import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Links to the pages around this one. The page is a part of the address, next to the filters. */
@Component({
  selector: 'app-pager',
  imports: [RouterLink, ButtonDirective],
  template: `
    @if (totalPages() > 1) {
      <nav [attr.aria-label]="t('pager.label')">
        @if (page() > 1) {
          <a
            pButton
            severity="secondary"
            [routerLink]="[]"
            [queryParams]="{ page: page() - 1 }"
            queryParamsHandling="merge"
            (click)="moved.emit()"
            >{{ t('pager.previous') }}</a
          >
        }
        <p>{{ t('pager.page', { page: page(), total: totalPages() }) }}</p>
        @if (page() < totalPages()) {
          <a
            pButton
            severity="secondary"
            [routerLink]="[]"
            [queryParams]="{ page: page() + 1 }"
            queryParamsHandling="merge"
            (click)="moved.emit()"
            >{{ t('pager.next') }}</a
          >
        }
      </nav>
    }
  `,
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: 0.75rem 1.25rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Pager {
  protected readonly t = inject(I18nService).t;

  readonly page = input.required<number>();
  readonly totalPages = input.required<number>();
  /** The link that was pressed is about to be replaced, so the page should move the focus. */
  readonly moved = output();
}
