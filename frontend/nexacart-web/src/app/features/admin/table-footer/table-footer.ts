import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { PagedResult } from '../../../core/api/models/api.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Pager } from '../../../shared/components/pager/pager';

/** Below a table: which part of the list it shows, and the way to the other parts. */
@Component({
  selector: 'app-table-footer',
  imports: [Pager],
  templateUrl: './table-footer.html',
  styleUrl: './table-footer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TableFooter {
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly list = input.required<PagedResult<unknown>>();
  /** The list is about to be replaced, so the page should move the focus to its start. */
  readonly moved = output();

  protected readonly range = computed(() => {
    const { items, page, totalPages, totalCount } = this.list();
    // Every page except the last one is full.
    const to = page < totalPages ? page * items.length : totalCount;
    return {
      from: this.i18n.formatNumber(to - items.length + 1),
      to: this.i18n.formatNumber(to),
      total: this.i18n.formatNumber(totalCount),
    };
  });
}
