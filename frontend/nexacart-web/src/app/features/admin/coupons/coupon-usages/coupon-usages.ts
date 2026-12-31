import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../../../core/auth/services/session.service';
import { CouponAdminService } from '../../../../core/coupons/coupon-admin.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';

/** The orders that have a coupon. */
@Component({
  selector: 'app-coupon-usages',
  imports: [RouterLink, LoadError, Pager],
  templateUrl: './coupon-usages.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../../../shared/styles/order.scss',
    '../../catalog/catalog-list.scss',
    '../../orders/order-rows/order-rows.scss',
  ],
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
}
