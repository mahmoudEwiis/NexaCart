import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { CustomerService } from '../../../../core/customers/customer.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { localPhoneNumber } from '../../../../shared/forms/validators';

const STATUSES = ['active', 'inactive'] as const;

/** Everybody who has an account in the store. The choices are in the address. */
@Component({
  selector: 'app-customers',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    LoadError,
    Pager,
    SelectField,
    TextField,
  ],
  templateUrl: './customers.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../../inventory/inventory.scss',
    '../../orders/order-rows/order-rows.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Customers {
  private readonly service = inject(CustomerService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    status: STATUSES.find((status) => status === this.status()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', status: '' });
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`customers.${status}`),
    })),
  ]);

  protected readonly customers = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { search, status, page } }) =>
      this.service.find({ search, isActive: status && status === 'active', page }),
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
}
