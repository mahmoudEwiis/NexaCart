import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { STOCK_CHANGE_TYPES, StockChange } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { DateField } from '../../../../shared/components/date-field/date-field';
import { startOf, toPeriod } from '../../../../shared/forms/days';
import { TableFooter } from '../../table-footer/table-footer';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Every change of the stock: what, when, why and by whom. The filters are in the address. */
@Component({
  selector: 'app-stock-history',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    LoadError,
    SelectField,
    TableFooter,
    TableModule,
    DateField,
    PageSkeleton,
  ],
  templateUrl: './history.html',
  styleUrl: './history.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StockHistory {
  private readonly service = inject(InventoryService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  // From the query of the address, where people can write anything.
  readonly variantId = input(undefined, { transform: toId });
  readonly type = input<string>();
  readonly from = input<string>();
  readonly to = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    variantId: this.variantId(),
    type: STOCK_CHANGE_TYPES.find((type) => type === this.type()),
    ...toPeriod(this.from(), this.to()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ type: '', from: '', to: '' });
  protected readonly typeOptions = computed(() => [
    { value: '', label: this.t('inventory.anyChange') },
    ...STOCK_CHANGE_TYPES.map((type) => ({
      value: type as string,
      label: this.t(`inventory.type.${type}`),
    })),
  ]);

  protected readonly changes = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { from, to, ...filter } }) =>
      this.service.history({
        ...filter,
        fromDate: from && startOf(from),
        // The whole last day counts.
        toDate: to && startOf(to, 1),
      }),
  });

  constructor() {
    effect(() => {
      const { type = '', from = '', to = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ type, from, to }, { emitEvent: false });
    });
    this.form.controls.type.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { type, from, to } = this.form.getRawValue();
    void this.router.navigate([], {
      queryParams: {
        variantId: this.variantId() ?? null,
        type: type || null,
        from: from || null,
        to: to || null,
      },
    });
  }

  protected typeKey({ type }: StockChange) {
    return `inventory.type.${type}` as const;
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(changes: readonly StockChange[]): StockChange[] {
    return changes as StockChange[];
  }

  protected signed(value: number): string {
    return value > 0 ? `+${value}` : `−${-value}`;
  }
}

function toId(value: string | undefined): number | undefined {
  const id = Number(value);
  return Number.isInteger(id) && id > 0 && id < 2 ** 31 ? id : undefined;
}
