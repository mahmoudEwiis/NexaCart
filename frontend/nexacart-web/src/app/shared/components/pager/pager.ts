import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { Router } from '@angular/router';
import { Paginator } from 'primeng/paginator';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Leads to the other pages of a list. The page is a part of the address, next to the filters. */
@Component({
  selector: 'app-pager',
  imports: [Paginator],
  templateUrl: './pager.html',
  styleUrl: './pager.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Pager {
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly page = input.required<number>();
  readonly totalPages = input.required<number>();
  /** The list is about to be replaced, so the page should move the focus to its start. */
  readonly moved = output();

  /** PrimeNG counts pages from zero. */
  protected move(index = 0): void {
    void this.router.navigate([], {
      queryParams: { page: index + 1 },
      queryParamsHandling: 'merge',
    });
    this.moved.emit();
  }
}
