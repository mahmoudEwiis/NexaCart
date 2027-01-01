import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReturnService } from '../../../../core/orders/admin-return.service';
import { AdminReturn, RETURN_STATUSES } from '../../../../core/orders/return.models';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { ReturnStatusBadge } from '../../../../shared/components/return-status/return-status';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TableFooter } from '../../table-footer/table-footer';

/** What customers give back. The choices are in the address. */
@Component({
  selector: 'app-admin-returns',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    ListSkeleton,
    LoadError,
    ReturnStatusBadge,
    SelectField,
    TableFooter,
    TableModule,
    TextField,
  ],
  templateUrl: './returns.html',
  styleUrl: './returns.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminReturns {
  private readonly service = inject(AdminReturnService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    status: RETURN_STATUSES.find((status) => status === this.status()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', status: '' });
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...RETURN_STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`return.status.${status}`),
    })),
  ]);

  protected readonly returns = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.service.find(params),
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

  protected reasonKey({ return: { reason } }: AdminReturn) {
    return `return.reason.${reason}` as const;
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly AdminReturn[]): AdminReturn[] {
    return items as AdminReturn[];
  }
}
