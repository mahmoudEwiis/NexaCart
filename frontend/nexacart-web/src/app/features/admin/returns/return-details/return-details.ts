import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminPayment } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { AdminReturnService } from '../../../../core/orders/admin-return.service';
import { AdminReturn, ReturnRequest } from '../../../../core/orders/return.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { ReturnLines } from '../../../../shared/components/return-lines/return-lines';
import { ReturnStatusBadge } from '../../../../shared/components/return-status/return-status';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { RefundDialog } from '../../orders/refund-dialog/refund-dialog';
import { ReturnAction, ReturnDialog } from '../return-dialog/return-dialog';

const ACTIONS: Partial<Readonly<Record<ReturnRequest['status'], readonly ReturnAction[]>>> = {
  Requested: ['approve', 'reject'],
  Approved: ['receive', 'reject'],
};

const ICONS: Readonly<Record<ReturnAction, string>> = {
  approve: 'pi-check',
  reject: 'pi-times',
  receive: 'pi-box',
};

/** One return, with everything an employee can do to it. */
@Component({
  selector: 'app-return-details',
  imports: [
    RouterLink,
    ButtonDirective,
    ListSkeleton,
    LoadError,
    Message,
    RefundDialog,
    ReturnDialog,
    ReturnLines,
    ReturnStatusBadge,
  ],
  templateUrl: './return-details.html',
  styleUrl: './return-details.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnDetails {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AdminReturnService);
  private readonly orders = inject(AdminOrderService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(ReturnDialog);
  private readonly refundDialog = viewChild.required(RefundDialog);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly details = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.service.get(params),
  });
  protected readonly actions = computed(() =>
    this.details.hasValue() ? (ACTIONS[this.details.value().return.status] ?? []) : [],
  );
  protected readonly canSeeOrder = computed(() => this.session.can('orders.read'));

  /** What the customer paid for the items and didn't get back. */
  protected readonly owed = computed(() => {
    if (!this.details.hasValue()) {
      return 0;
    }
    const { status, itemsValue, refundedAmount } = this.details.value().return;
    // In whole piasters, because fractions of numbers aren't exact.
    return status === 'Received'
      ? Math.max(0, Math.round((itemsValue - refundedAmount) * 100) / 100)
      : 0;
  });
  /** The order knows the payment that the money comes from. */
  protected readonly order = rxResource({
    params: () =>
      this.owed() > 0 &&
      this.canSeeOrder() &&
      this.session.can('payments.refund') &&
      this.details.hasValue()
        ? this.details.value().return.orderId
        : undefined,
    stream: ({ params }) => this.orders.get(params),
  });
  protected readonly payment = computed(() =>
    this.order.hasValue()
      ? this.order
          .value()
          .payments.find(({ status, refundable }) => status === 'Paid' && refundable > 0)
      : undefined,
  );

  protected iconOf(action: ReturnAction): string {
    return ICONS[action];
  }

  protected async run(action: ReturnAction, details: AdminReturn): Promise<void> {
    const changed = await this.dialog().open(action, details);
    if (changed) {
      this.details.set(changed);
      this.toast.success('orders.saved');
      // The button that was pressed is gone.
      this.heading()?.nativeElement.focus();
    } else {
      // It may have been refused because somebody else changed the return.
      this.details.reload();
    }
  }

  protected async refund(payment: AdminPayment, request: ReturnRequest): Promise<void> {
    const amount = Math.min(this.owed(), payment.refundable);
    const refund = await this.refundDialog().open(payment, amount, request.id);
    if (refund) {
      this.heading()?.nativeElement.focus();
    }
    // Without an answer, the refund may have been made.
    this.details.reload();
    this.order.reload();
  }
}
