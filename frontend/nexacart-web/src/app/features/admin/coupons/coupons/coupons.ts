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
import { ProgressBar } from 'primeng/progressbar';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { CouponAdminService } from '../../../../core/coupons/coupon-admin.service';
import { COUPON_STATES, CouponSummary } from '../../../../core/coupons/coupon.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { lastDayBefore } from '../../../../shared/forms/days';
import { CopyButton } from '../../copy-button/copy-button';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** From here on, the bar warns that a coupon is almost used up. */
const NEARLY_FULL = 80;

/** All coupons. The choices are in the address. */
@Component({
  selector: 'app-coupons',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    CopyButton,
    EmptyState,
    LoadError,
    ProgressBar,
    RowMenu,
    StatusTabs,
    TableFooter,
    TableModule,
    Tag,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './coupons.html',
  styleUrl: './coupons.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Coupons {
  private readonly service = inject(CouponAdminService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly state = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    state: COUPON_STATES.find((state) => state === this.state()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '' });

  protected readonly coupons = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => ({ search: this.search() }),
    stream: ({ params }) => this.service.count(params.search),
  });
  protected readonly shownState = computed(() => this.filter().state ?? null);
  protected readonly tabs = computed((): StatusTab[] => {
    // The tabs also work without the numbers.
    const counts = this.counts.hasValue() ? this.counts.value() : null;
    return [
      {
        value: null,
        label: 'list.all',
        count: counts && Object.values(counts).reduce((sum, count) => sum + count, 0),
      },
      ...COUPON_STATES.map((state) => ({
        value: state,
        label: `coupon.state.${state}` as const,
        count: counts && counts[state],
      })),
    ];
  });

  protected readonly busy = signal(false);
  protected readonly toDelete = signal<CouponSummary | null>(null);

  constructor() {
    effect(() => {
      this.form.setValue({ search: this.search() ?? '' });
    });
  }

  protected apply(): void {
    const search = this.form.getRawValue().search.trim() || null;
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search, page: null },
      queryParamsHandling: 'merge',
    });
  }

  protected discountOf({ discountType, discountValue }: CouponSummary): string {
    return discountType === 'FreeShipping'
      ? this.t('coupon.type.FreeShipping')
      : this.t('coupon.off', {
          amount:
            discountType === 'Percentage'
              ? `${discountValue}%`
              : this.i18n.formatPrice(discountValue ?? 0),
        });
  }

  protected termsOf(coupon: CouponSummary): string {
    const { maximumDiscountAmount, minimumOrderAmount, perCustomerUsageLimit } = coupon;
    return [
      maximumDiscountAmount !== null &&
        this.t('coupon.upTo', { amount: this.i18n.formatPrice(maximumDiscountAmount) }),
      minimumOrderAmount !== null &&
        this.t('coupon.fromAmount', { amount: this.i18n.formatPrice(minimumOrderAmount) }),
      perCustomerUsageLimit !== null &&
        this.t('coupon.perCustomer', { count: this.i18n.formatNumber(perCustomerUsageLimit) }),
      coupon.isRestricted && this.t('coupon.restricted'),
    ]
      .filter(Boolean)
      .join(' · ');
  }

  protected startOf({ startsAt }: CouponSummary): string | null {
    return startsAt && this.t('coupon.from', { day: this.i18n.formatDay(startsAt) });
  }

  protected endOf({ endsAt }: CouponSummary): string {
    return endsAt
      ? this.t('coupon.until', { day: this.i18n.formatDay(lastDayBefore(endsAt)) })
      : this.t('coupon.noEnd');
  }

  /** In percent. */
  protected usageOf({ usedCount, totalUsageLimit }: CouponSummary): number {
    return totalUsageLimit ? Math.min(100, (usedCount / totalUsageLimit) * 100) : 0;
  }

  protected barColorOf(coupon: CouponSummary): string {
    const { state } = coupon;
    if (state !== 'Active' && state !== 'Scheduled') {
      return 'var(--ink-soft)';
    }
    return this.usageOf(coupon) >= NEARLY_FULL ? '#b45309' : 'var(--brand)';
  }

  /** Turning on a coupon that is over would change nothing. */
  protected canSwitch({ state }: CouponSummary): boolean {
    return state !== 'Expired' && state !== 'UsedUp';
  }

  protected actionsOf(coupon: CouponSummary): readonly RowAction[] {
    return [
      {
        label: 'coupon.usages',
        icon: 'pi-receipt',
        link: ['/admin/coupons', coupon.id, 'usages'],
      },
      {
        label: 'coupon.duplicate',
        icon: 'pi-clone',
        link: ['/admin/coupons', 'new'],
        query: { from: coupon.id },
      },
      ...(coupon.usedCount === 0
        ? [
            {
              label: 'form.delete',
              icon: 'pi-trash',
              run: () => void this.delete(coupon),
              danger: true,
            } as const,
          ]
        : []),
    ];
  }

  /** Nothing is asked, because it can be taken back. */
  protected async setActive(
    { id, code }: Pick<CouponSummary, 'id' | 'code'>,
    isActive: boolean,
    button: HTMLElement,
  ): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      const { state } = await firstValueFrom(this.service.setActive(id, isActive));
      // The row stays where it is, even when the list is only of the others, so a mistake is easy to see.
      this.coupons.update(
        (list) =>
          list && {
            ...list,
            items: list.items.map((item) => (item.id === id ? { ...item, state } : item)),
          },
      );
      this.toast.success(
        isActive ? 'coupon.resumed' : 'coupon.paused',
        { code },
        {
          label: 'form.undo',
          run: () => {
            // The message goes away together with its button.
            button.focus();
            void this.setActive({ id, code }, !isActive, button);
          },
        },
      );
    } catch (error) {
      this.toast.error(errorKey(error));
      this.coupons.reload();
    } finally {
      this.busy.set(false);
      this.counts.reload();
    }
  }

  private async delete(coupon: CouponSummary): Promise<void> {
    this.toDelete.set(coupon);
    if (!(await this.confirmation().ask()) || this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.service.delete(coupon.id));
      this.toast.success('form.deleted');
      // The row that had the focus is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      this.coupons.reload();
      this.counts.reload();
    }
  }

  protected stateKey({ state }: CouponSummary) {
    return `coupon.state.${state}` as const;
  }

  protected severityOf({ state }: CouponSummary) {
    return state === 'Active' ? 'success' : state === 'Scheduled' ? 'info' : 'secondary';
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: CouponSummary): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly CouponSummary[]): CouponSummary[] {
    return items as CouponSummary[];
  }
}
