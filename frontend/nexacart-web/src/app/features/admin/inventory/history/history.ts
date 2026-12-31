import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { STOCK_CHANGE_TYPES } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';

/** Every change of the stock: what, when, why and by whom. The filters are in the address. */
@Component({
  selector: 'app-stock-history',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    LoadError,
    Pager,
    SelectField,
    TextField,
  ],
  templateUrl: './history.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../inventory.scss',
  ],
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

  private readonly filter = computed(() => {
    const [from, to] = [toDay(this.from()), toDay(this.to())];
    const reversed = from && to && from > to;
    return {
      variantId: this.variantId(),
      type: STOCK_CHANGE_TYPES.find((type) => type === this.type()),
      from: reversed ? to : from,
      to: reversed ? from : to,
    };
  });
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
      this.form.setValue({ type, from, to });
    });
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

  protected signed(value: number): string {
    return value > 0 ? `+${value}` : `−${-value}`;
  }
}

function toId(value: string | undefined): number | undefined {
  const id = Number(value);
  return Number.isInteger(id) && id > 0 && id < 2 ** 31 ? id : undefined;
}

/** Ignores what isn't a day, such as 2026-02-31. */
function toDay(value: string | undefined): string | undefined {
  return value && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(value))
    ? value
    : undefined;
}

/** The first moment of a day where the employee is, or of a day after it. */
function startOf(day: string, daysLater = 0): string {
  const [year, month, date] = day.split('-').map(Number);
  return new Date(year, month - 1, date + daysLater).toISOString();
}
