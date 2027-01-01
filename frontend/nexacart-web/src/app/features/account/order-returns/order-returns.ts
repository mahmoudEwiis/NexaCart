import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Order } from '../../../core/orders/order.models';
import { ReturnRequest } from '../../../core/orders/return.models';
import { ReturnService } from '../../../core/orders/return.service';
import { ToastService } from '../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { ReturnLines } from '../../../shared/components/return-lines/return-lines';
import { ReturnStatusBadge } from '../../../shared/components/return-status/return-status';
import { Message } from 'primeng/message';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';

/** What the customer gave back of a delivered order, and the way to give back more. */
@Component({
  selector: 'app-order-returns',
  imports: [
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    ReturnLines,
    ReturnStatusBadge,
    Message,
    ListSkeleton,
  ],
  templateUrl: './order-returns.html',
  styleUrl: './order-returns.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderReturns {
  private readonly toast = inject(ToastService);
  private readonly returns = inject(ReturnService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly dialog = viewChild.required(ConfirmDialog);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');

  readonly order = input.required<Order>();
  /** The customer can return other items now. */
  readonly changed = output();

  private readonly orderId = computed(() => this.order().id);
  protected readonly requests = rxResource({
    params: () => this.orderId(),
    stream: ({ params }) => this.returns.find(params),
  });
  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  protected explanation({ status, refundedAmount }: ReturnRequest): TranslationKey {
    return status === 'Received' && refundedAmount > 0
      ? 'return.explain.Refunded'
      : `return.explain.${status}`;
  }

  protected async cancel({ id }: ReturnRequest): Promise<void> {
    if (this.busy() || !(await this.dialog().ask())) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.returns.cancel(id));
      this.toast.success('return.cancelled');
      // The button that was pressed is gone.
      this.heading()?.nativeElement.focus();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
    // After a refusal too: the store may just have received the items.
    this.requests.reload();
    this.changed.emit();
  }
}
