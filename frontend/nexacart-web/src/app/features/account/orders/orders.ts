import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { PagedResult } from '../../../core/api/models/api.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderSummary } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderStatusBadge } from '../../../shared/components/order-status/order-status';
import { Pager } from '../../../shared/components/pager/pager';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';

@Component({
  selector: 'app-orders',
  imports: [
    RouterLink,
    ButtonDirective,
    LoadError,
    OrderStatusBadge,
    Pager,
    EmptyState,
    ListSkeleton,
  ],
  templateUrl: './orders.html',
  styleUrl: './orders.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Orders {
  private readonly service = inject(OrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** From the address, where people can write anything. */
  readonly page = input<string>();
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly orders = rxResource({
    params: () => this.pageNumber(),
    stream: ({ params }) => this.service.find(params),
  });
  /** Keeps the last list while the next one is loading, so the page doesn't jump. */
  protected readonly shown = linkedSignal<
    PagedResult<OrderSummary> | undefined,
    PagedResult<OrderSummary> | undefined
  >({
    source: () => (this.orders.hasValue() ? this.orders.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  protected focusHeading(): void {
    this.heading().nativeElement.focus();
  }
}
