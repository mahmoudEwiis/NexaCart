import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderService } from '../../../core/orders/order.service';
import { CheckoutSteps } from '../../../shared/components/checkout-steps/checkout-steps';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { PayButton } from '../../../shared/components/pay-button/pay-button';
import { START_PAYING } from './start-paying';
import { PageSkeleton } from '../../../shared/components/page-skeleton/page-skeleton';

/** In milliseconds. The provider usually tells the store within seconds. */
const CHECK_EVERY = 3000;
const MAX_CHECKS = 20;

type State = 'leaving' | 'waiting' | 'paid' | 'failed' | 'cancelled' | 'notOnline';

const ICONS: Readonly<Record<State, string>> = {
  leaving: 'pi-credit-card',
  waiting: 'pi-clock',
  paid: 'pi-check',
  failed: 'pi-times',
  cancelled: 'pi-times',
  notOnline: 'pi-receipt',
};

/**
 * The way to the page of the payment provider, and the way back. Coming back proves nothing, so this shows what the store
 * knows, and asks again for a while.
 */
@Component({
  selector: 'app-payment-page',
  imports: [
    RouterLink,
    ButtonDirective,
    CheckoutSteps,
    LoadError,
    Message,
    PayButton,
    PageSkeleton,
  ],
  templateUrl: './payment-page.html',
  styleUrls: [
    '../../../shared/styles/page.scss',
    '../../../shared/styles/result.scss',
    './payment-page.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaymentPage {
  private readonly orders = inject(OrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });

  /** Right after ordering. Not when the customer comes back, because then this is another visit of the page. */
  protected readonly leaving = signal(
    inject(Router).currentNavigation()?.extras.state === START_PAYING,
  );
  protected readonly state = computed<State | null>(() => {
    if (!this.order.hasValue()) {
      return null;
    }
    const { status, onlinePayment, payBefore } = this.order.value();
    if (status === 'Cancelled') {
      return 'cancelled';
    }
    if (onlinePayment === 'Paid') {
      return 'paid';
    }
    if (!payBefore) {
      return 'notOnline';
    }
    return this.leaving() ? 'leaving' : onlinePayment === 'Failed' ? 'failed' : 'waiting';
  });
  protected readonly icon = computed(() => ICONS[this.state() ?? 'waiting']);

  private readonly checks = linkedSignal({ source: this.id, computation: () => 0 });
  protected readonly checking = computed(
    () => this.state() === 'waiting' && this.checks() < MAX_CHECKS,
  );

  private readonly payButton = viewChild(PayButton);

  constructor() {
    effect(() => {
      const button = this.payButton();
      if (button && untracked(this.leaving)) {
        void untracked(() => button.pay());
      }
    });
    effect((onCleanup) => {
      // Every check changes the number, which starts the next one.
      this.checks();
      if (this.checking()) {
        const timer = setTimeout(() => void this.check(), CHECK_EVERY);
        onCleanup(() => clearTimeout(timer));
      }
    });
  }

  protected checkAgain(): void {
    this.checks.set(0);
  }

  protected onStopped(): void {
    this.leaving.set(false);
    this.checks.set(0);
    this.order.reload();
  }

  private async check(): Promise<void> {
    const id = this.id();
    try {
      const order = await firstValueFrom(this.orders.get(Number(id)));
      if (id === this.id()) {
        this.order.set(order);
      }
    } catch {
      // What is on the screen is still true, and the next check may work.
    }
    this.checks.update((count) => count + 1);
  }
}
