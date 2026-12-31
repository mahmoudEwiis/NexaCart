import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { InventoryItem, STOCK_STATUSES } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { AdjustmentDialog } from '../adjustment-dialog/adjustment-dialog';
import { ThresholdDialog } from '../threshold-dialog/threshold-dialog';

/** The stock of every variant, or only what is running out. The choices are in the address. */
@Component({
  selector: 'app-inventory',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    AdjustmentDialog,
    LoadError,
    Pager,
    SelectField,
    TextField,
    ThresholdDialog,
  ],
  templateUrl: './inventory.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../inventory.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Inventory {
  private readonly service = inject(InventoryService);
  private readonly router = inject(Router);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly adjustmentDialog = viewChild.required(AdjustmentDialog);
  private readonly thresholdDialog = viewChild.required(ThresholdDialog);

  // From the query of the address.
  readonly view = input<string>();
  readonly search = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  protected readonly low = computed(() => this.view() === 'low');
  private readonly filter = computed(() => ({
    search: this.search(),
    status: STOCK_STATUSES.find((status) => status === this.status()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', status: '' });
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...STOCK_STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`inventory.status.${status}`),
    })),
  ]);

  protected readonly stock = rxResource({
    params: () => ({
      ...this.filter(),
      low: this.low(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { low, ...filter } }) =>
      low ? this.service.findLow(filter.page) : this.service.find(filter),
  });

  protected readonly canAdjust = computed(() => this.session.can('inventory.adjust'));
  /** The last change, for the language that is chosen now. */
  private readonly changed = signal<InventoryItem | null>(null);
  protected readonly message = computed(() => {
    const item = this.changed();
    return item ? this.t('inventory.saved', { sku: item.sku, quantity: item.available }) : '';
  });

  constructor() {
    effect(() => {
      const { search = '', status = '' } = this.filter();
      this.form.setValue({ search, status });
    });
  }

  protected apply(): void {
    const { search, status } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, status: status || null },
    });
  }

  protected async adjust(item: InventoryItem): Promise<void> {
    this.show(await this.adjustmentDialog().open(item));
  }

  protected async setThreshold(item: InventoryItem): Promise<void> {
    this.show(await this.thresholdDialog().open(item));
  }

  private show(item: InventoryItem | null): void {
    if (!item) {
      return;
    }
    this.changed.set(item);
    if (this.low() || this.filter().status) {
      // The row that was pressed may not belong to this list any more.
      this.heading().nativeElement.focus();
    }
    this.stock.reload();
  }
}
