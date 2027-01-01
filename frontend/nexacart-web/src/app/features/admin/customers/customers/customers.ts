import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import {
  Customer,
  CustomerSort,
  CustomerSummary,
} from '../../../../core/customers/customer.models';
import { CustomerService } from '../../../../core/customers/customer.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { CopyButton } from '../../copy-button/copy-button';
import { DeactivateDialog } from '../../deactivate-dialog/deactivate-dialog';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const STATUSES = ['active', 'inactive'] as const;

/** What the address says for each order of the list. */
const SORTS = {
  newest: 'Newest',
  paid: 'HighestPaid',
  order: 'LastOrder',
} as const satisfies Record<string, CustomerSort>;
type Sort = keyof typeof SORTS;
const SORT_NAMES = Object.keys(SORTS) as Sort[];

/** How many colors there are behind the letters. */
const TINTS = 5;

/** Everybody who has an account in the store. The choices are in the address. */
@Component({
  selector: 'app-customers',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    CopyButton,
    DeactivateDialog,
    EmptyState,
    LoadError,
    RowMenu,
    SelectField,
    StatusTabs,
    TableFooter,
    TableModule,
    Tag,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './customers.html',
  styleUrl: './customers.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Customers {
  private readonly service = inject(CustomerService);
  private readonly router = inject(Router);
  private readonly session = inject(SessionService);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;

  private readonly dialog = viewChild.required(DeactivateDialog);

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly status = input<string>();
  readonly sort = input<string>();
  readonly page = input<string>();

  protected readonly shownStatus = computed(
    () => STATUSES.find((status) => status === this.status()) ?? null,
  );
  private readonly shownSort = computed(
    (): Sort => SORT_NAMES.find((sort) => sort === this.sort()) ?? 'newest',
  );

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', sort: '' });
  protected readonly sortOptions = computed(() =>
    SORT_NAMES.map((sort) => ({ value: sort as string, label: this.t(`customers.sort.${sort}`) })),
  );

  protected readonly customers = rxResource({
    params: () => ({
      search: this.search(),
      isActive: this.shownStatus() === null ? undefined : this.shownStatus() === 'active',
      sort: SORTS[this.shownSort()],
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => ({ search: this.search() }),
    stream: ({ params }) => this.service.count(params.search),
  });
  protected readonly tabs = computed((): StatusTab[] => {
    // The tabs also work without the numbers.
    const counts = this.counts.hasValue() ? this.counts.value() : null;
    return [
      { value: null, label: 'list.all', count: counts && counts.active + counts.inactive },
      ...STATUSES.map((status) => ({
        value: status,
        label: `customers.${status}` as const,
        count: counts && counts[status],
      })),
    ];
  });

  protected readonly canSeeOrders = computed(() => this.session.can('orders.read'));
  private readonly canManage = computed(() => this.session.can('customers.manage'));
  private busy = false;

  constructor() {
    effect(() => {
      // Without an event, which would look like a new choice.
      this.form.setValue(
        { search: this.search() ?? '', sort: this.shownSort() },
        { emitEvent: false },
      );
    });
    this.form.controls.sort.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, sort } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        search: search.trim() || null,
        sort: sort === 'newest' ? null : sort,
        page: null,
      },
      queryParamsHandling: 'merge',
    });
  }

  /** Stands for a picture, which customers don't have. */
  protected letterOf({ fullName }: CustomerSummary): string {
    return [...fullName.trim()][0]?.toUpperCase() ?? '';
  }

  /** The same customer always has the same color. */
  protected tintOf({ id }: CustomerSummary): string {
    return `tint-${id.charCodeAt(0) % TINTS}`;
  }

  protected lastOrderOf(moment: string): string {
    const day = new Date(moment).toDateString();
    const yesterday = new Date();
    yesterday.setDate(yesterday.getDate() - 1);
    if (day === new Date().toDateString()) {
      return this.t('customers.today');
    }
    return day === yesterday.toDateString()
      ? this.t('customers.yesterday')
      : this.i18n.formatDay(moment);
  }

  protected actionsOf(customer: CustomerSummary): readonly RowAction[] {
    const canManage = this.canManage() && !customer.isEmployee;
    return [
      { label: 'customers.open', icon: 'pi-eye', link: ['/admin/customers', customer.id] },
      {
        label: 'customers.sendEmail',
        icon: 'pi-envelope',
        url: `mailto:${customer.email}`,
      },
      ...(canManage && customer.isActive
        ? [
            {
              label: 'customers.deactivate',
              icon: 'pi-ban',
              run: () => void this.deactivate(customer),
              danger: true,
            } as const,
          ]
        : []),
      ...(canManage && !customer.isActive
        ? [
            {
              label: 'customers.activate',
              icon: 'pi-check-circle',
              run: () => void this.activate(customer),
            } as const,
          ]
        : []),
    ];
  }

  private async deactivate({ id, fullName }: CustomerSummary): Promise<void> {
    const changed = await this.dialog().open(fullName, (reason) =>
      this.service.deactivate(id, reason),
    );
    if (changed) {
      this.show(changed);
    }
  }

  private async activate({ id }: CustomerSummary): Promise<void> {
    if (this.busy) {
      return;
    }
    this.busy = true;
    try {
      this.show(await firstValueFrom(this.service.activate(id)));
    } catch (error) {
      this.toast.error(errorKey(error));
      this.customers.reload();
      this.counts.reload();
    } finally {
      this.busy = false;
    }
  }

  private show({ customer }: Customer): void {
    // The row stays where it is, even when the list is only of the others, so a mistake is easy to see.
    this.customers.update(
      (list) =>
        list && {
          ...list,
          items: list.items.map((item) => (item.id === customer.id ? customer : item)),
        },
    );
    this.toast.success(customer.isActive ? 'customers.activated' : 'customers.deactivated', {
      name: customer.fullName,
    });
    this.counts.reload();
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: CustomerSummary): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly CustomerSummary[]): CustomerSummary[] {
    return items as CustomerSummary[];
  }
}
