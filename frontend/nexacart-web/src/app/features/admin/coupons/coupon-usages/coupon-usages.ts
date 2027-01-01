import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TableModule } from 'primeng/table';
import { SessionService } from '../../../../core/auth/services/session.service';
import { CouponAdminService } from '../../../../core/coupons/coupon-admin.service';
import { CouponUsage } from '../../../../core/coupons/coupon.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TableFooter } from '../../table-footer/table-footer';

/** The orders that have a coupon. */
@Component({
  selector: 'app-coupon-usages',
  imports: [RouterLink, EmptyState, ListSkeleton, LoadError, TableFooter, TableModule],
  templateUrl: './coupon-usages.html',
  styleUrl: './coupon-usages.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CouponUsages {
  private readonly service = inject(CouponAdminService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly canOpenOrders = inject(SessionService).can('orders.read');

  /** From the route. */
  readonly id = input.required<string>();
  /** From the query of the address, where people can write anything. */
  readonly page = input<string>();

  private readonly couponId = computed(() => Number(this.id()));
  protected readonly coupon = rxResource({
    params: () => this.couponId(),
    stream: ({ params }) => this.service.get(params),
  });
  protected readonly usages = rxResource({
    params: () => ({
      id: this.couponId(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { id, page } }) => this.service.usages(id, page),
  });

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly CouponUsage[]): CouponUsage[] {
    return items as CouponUsage[];
  }
}
