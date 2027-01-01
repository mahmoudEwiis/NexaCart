import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { RadioButton } from 'primeng/radiobutton';
import { firstValueFrom } from 'rxjs';
import { ApiError, errorKey } from '../../../core/api/models/api-error';
import { CartService } from '../../../core/cart/cart.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { PaymentMethod } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import { Address } from '../../../core/shipping/address.models';
import { AddressService } from '../../../core/shipping/address.service';
import { AddressLines } from '../../../shared/components/address-lines/address-lines';
import { CheckoutSteps } from '../../../shared/components/checkout-steps/checkout-steps';
import { CouponBox } from '../../../shared/components/coupon-box/coupon-box';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderSkeleton } from '../../../shared/components/order-skeleton/order-skeleton';
import { PriceBreakdown } from '../../../shared/components/price-breakdown/price-breakdown';
import { START_PAYING } from '../payment-page/start-paying';
import { AddressForm } from '../../account/address-form/address-form';

@Component({
  selector: 'app-checkout-page',
  imports: [
    FormsModule,
    RouterLink,
    ButtonDirective,
    AddressForm,
    AddressLines,
    CheckoutSteps,
    CouponBox,
    EmptyState,
    LoadError,
    Message,
    OrderSkeleton,
    PriceBreakdown,
    RadioButton,
  ],
  templateUrl: './checkout-page.html',
  styleUrls: [
    '../../../shared/styles/page.scss',
    '../../../shared/styles/with-summary.scss',
    './checkout-page.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckoutPage {
  private readonly orders = inject(OrderService);
  private readonly addressService = inject(AddressService);
  private readonly router = inject(Router);
  protected readonly cart = inject(CartService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /**
   * The same for every attempt on this page. When an answer is lost, trying again returns the order that was already
   * placed, instead of placing another one.
   */
  private readonly key = crypto.randomUUID();

  protected readonly addresses = rxResource({ stream: () => this.addressService.getAll() });
  private readonly saved = computed(() =>
    this.addresses.hasValue() ? this.addresses.value() : undefined,
  );
  /** The default one first, and then what the customer chose for as long as it exists. */
  protected readonly addressId = linkedSignal<readonly Address[] | undefined, number | undefined>({
    source: this.saved,
    computation: (saved, previous) =>
      saved === undefined || saved.some(({ id }) => id === previous?.value)
        ? previous?.value
        : saved[0]?.id,
  });

  private readonly wantsToAdd = signal(false);
  protected readonly adding = computed(() => this.wantsToAdd() || this.saved()?.length === 0);
  protected readonly governorates = rxResource({
    params: () => this.adding() || undefined,
    stream: () => this.addressService.governorates(),
  });

  protected readonly preview = rxResource({
    params: () => this.addressId(),
    stream: ({ params }) => this.orders.preview(params),
  });
  /** Null while it is loading, and when the cart can't be ordered to this address. */
  protected readonly price = computed(() =>
    this.preview.hasValue() ? this.preview.value().price : null,
  );
  /** The preview is newer, but there is none without an address that the store delivers to. */
  protected readonly items = computed(
    () => (this.preview.hasValue() ? this.preview.value().cart : this.cart.cart())?.items ?? [],
  );
  protected readonly hasProblems = computed(
    () => this.preview.hasValue() && this.preview.value().price === null,
  );
  /** True when another address may help. */
  protected readonly noDelivery = computed(() => {
    const error = this.preview.error();
    return error instanceof ApiError && error.code === 'no_delivery';
  });

  /** Stays the same while the price for another address is loading. */
  protected readonly paymentMethods = linkedSignal<
    readonly PaymentMethod[] | undefined,
    readonly PaymentMethod[]
  >({
    source: () => (this.preview.hasValue() ? this.preview.value().paymentMethods : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value ?? ['CashOnDelivery'],
  });
  /** What the customer chose, for as long as it is possible. */
  protected readonly paymentMethod = linkedSignal<readonly PaymentMethod[], PaymentMethod>({
    source: this.paymentMethods,
    computation: (methods, previous) =>
      previous && methods.includes(previous.value) ? previous.value : 'CashOnDelivery',
  });

  /** The one that is in the price. */
  protected readonly couponCode = computed(() => {
    const coupon = this.preview.hasValue() ? this.preview.value().cart.coupon : null;
    return coupon && !coupon.problem ? coupon.code : null;
  });
  /** The server doesn't take an order with a coupon that does nothing, so nobody pays more than expected. */
  protected readonly ready = computed(
    () => this.price() !== null && !this.preview.isLoading() && !this.cart.cart()?.coupon?.problem,
  );

  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  constructor() {
    // Prices and stock may have changed. The first load is up to the service.
    if (this.cart.cart() || this.cart.error()) {
      void this.cart.reload();
    }
  }

  protected choose(addressId: number): void {
    this.addressId.set(addressId);
    this.error.set(null);
  }

  protected add(): void {
    this.wantsToAdd.set(true);
    this.heading().nativeElement.focus();
  }

  protected onSaved(address: Address): void {
    this.addresses.update((saved) => [...(saved ?? []), address]);
    this.addressId.set(address.id);
    this.stopAdding();
  }

  protected onCancelled(): void {
    if (this.saved()?.length === 0) {
      void this.router.navigateByUrl('/cart');
    } else {
      this.stopAdding();
    }
  }

  protected async place(): Promise<void> {
    const addressId = this.addressId();
    const price = this.price();
    if (this.busy() || addressId === undefined || !price || !this.ready()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const order = await firstValueFrom(
        this.orders.place(
          { addressId, paymentMethod: this.paymentMethod(), expectedTotal: price.grandTotal },
          this.key,
        ),
      );
      // Going back must not lead to a checkout without a cart.
      await (order.payBefore
        ? this.router.navigate(['/checkout/payment', order.id], {
            replaceUrl: true,
            state: START_PAYING,
          })
        : this.router.navigate(['/checkout/done', order.id], { replaceUrl: true }));
      void this.cart.reload();
    } catch (error) {
      this.error.set(errorKey(error));
      // Without a clear refusal the order may have been placed. Trying again tells, so everything stays as it is.
      if (error instanceof ApiError && error.status >= 400 && error.status < 500) {
        // What is on the screen is out of date, so show what the customer can order now.
        this.addresses.reload();
        this.preview.reload();
        void this.cart.reload();
      }
    } finally {
      this.busy.set(false);
    }
  }

  private stopAdding(): void {
    this.wantsToAdd.set(false);
    // The button that was pressed is gone.
    this.heading().nativeElement.focus();
  }
}
