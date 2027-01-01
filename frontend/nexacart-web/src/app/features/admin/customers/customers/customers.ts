import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { CustomerSummary } from '../../../../core/customers/customer.models';
import { CustomerService } from '../../../../core/customers/customer.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { TableFooter } from '../../table-footer/table-footer';

const STATUSES = ['active', 'inactive'] as const;

/** Everybody who has an account in the store. The choices are in the address. */
@Component({
  selector: 'app-customers',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    ListSkeleton,
    LoadError,
    SelectField,
    TableFooter,
    TableModule,
    Tag,
    TextField,
  ],
  templateUrl: './customers.html',
  styleUrl: './customers.scss',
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
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, status }, { emitEvent: false });
    });
    this.form.controls.status.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, status } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, status: status || null },
    });
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly CustomerSummary[]): CustomerSummary[] {
    return items as CustomerSummary[];
  }
}
