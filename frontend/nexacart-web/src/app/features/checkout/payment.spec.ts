import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { SessionService } from '../../core/auth/services/session.service';
import { Cart } from '../../core/cart/cart.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { OPEN_PAGE } from '../../core/open-page';
import { Order } from '../../core/orders/order.models';
import { customer, loginAs } from '../../testing/users';

const address = {
  id: 5,
  recipientName: 'Sara Ali',
  phoneNumber: '+201012345678',
  governorate: { id: 1, nameEn: 'Cairo', nameAr: 'القاهرة' },
  city: 'Nasr City',
  street: 'Makram Ebeid',
  buildingNumber: '12',
  additionalDetails: null,
  isDefault: true,
};
const cart = {
  items: [
    {
      id: '1',
      variantId: '11',
      sku: 'S',
      product: { id: '1', name: 'Shirt', nameAr: null, slug: 'shirt' },
      image: null,
      attributes: [],
      price: 100,
      compareAtPrice: null,
      quantity: 1,
      maxQuantity: 5,
      lineTotal: 100,
      problem: null,
    },
  ],
  itemCount: 1,
  subtotal: 100,
  canCheckout: true,
  coupon: null,
} satisfies Cart;
const price = { subtotal: 100, discountTotal: 0, shippingFee: 60, taxTotal: 0, grandTotal: 160 };

const waiting: Order = {
  id: '40',
  number: '270101-048213',
  status: 'Pending',
  paymentMethod: 'Online',
  ...price,
  createdAt: '2027-01-01T10:00:00Z',
  items: [],
  address: {
    recipientName: 'Sara Ali',
    phoneNumber: '+201012345678',
    governorateName: 'Cairo',
    governorateNameAr: 'القاهرة',
    city: 'Nasr City',
    street: 'Makram Ebeid',
    buildingNumber: '12',
    additionalDetails: null,
  },
  couponCode: null,
  history: [],
  shipment: null,
  canCancel: true,
  payBefore: '2027-01-01T10:30:00Z',
  onlinePayment: null,
  returnBefore: null,
  refunds: [],
};
const paid: Order = { ...waiting, status: 'Confirmed', payBefore: null, onlinePayment: 'Paid' };

describe('online payment', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  let calls: string[];
  const leave = vi.fn<(url: string) => void>();

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    leave.mockReset();
    answers = {
      'POST auth/login': loginAs(customer),
      'POST cart/merge': { cart, changes: [] },
      'GET cart': cart,
      'GET addresses': [address],
      'GET wishlist/product-ids': [],
      'GET orders/preview': { cart, price, paymentMethods: ['CashOnDelivery', 'Online'] },
      'POST orders': waiting,
      'GET orders/40': waiting,
      'POST payments/checkout': { checkoutUrl: 'https://pay.example/1' },
    };
    const answer = (call: string, body?: unknown) => {
      calls.push(body ? `${call} ${JSON.stringify(body)}` : call);
      const result = answers[call];
      return result instanceof Observable
        ? result
        : result instanceof Error
          ? throwError(() => result)
          : of(result);
    };
    type Path = readonly (string | number)[];
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: OPEN_PAGE, useValue: leave },
        {
          provide: ApiService,
          useValue: {
            get: (path: Path) => answer(`GET ${path.join('/')}`),
            post: (path: Path, body?: unknown) => answer(`POST ${path.join('/')}`, body),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
    await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
  });

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const main = () => page.querySelector('app-storefront-layout main')!;
  const heading = () => main().querySelector('h1')?.textContent.trim();
  const started = () => calls.filter((call) => call.startsWith('POST payments'));
  const loads = () => calls.filter((call) => call === 'GET orders/40').length;

  async function press(label: string): Promise<void> {
    [...main().querySelectorAll<HTMLElement>(':is(a, button)')]
      .find((element) => element.textContent.trim() === label)!
      .click();
    await settle();
  }

  it('leads from the checkout to the page of the provider', async () => {
    await open('/checkout');
    const methods = [...main().querySelectorAll<HTMLInputElement>('input[name="paymentMethod"]')];
    expect(methods.map(({ checked }) => checked)).toEqual([true, false]);
    methods[1].click();
    await settle();
    await press('Place order and pay');

    expect(calls).toContain(
      'POST orders {"addressId":5,"paymentMethod":"Online","expectedTotal":160}',
    );
    expect(TestBed.inject(Router).url).toBe('/checkout/payment/40');
    expect(heading()).toBe('Taking you to the payment page…');
    expect(started()).toEqual(['POST payments/checkout {"orderId":"40"}']);
    expect(leave).toHaveBeenCalledExactlyOnceWith('https://pay.example/1');
  });

  it('keeps the order when the provider can not be reached', async () => {
    answers['POST payments/checkout'] = new ApiError(503, 'payment_provider_unavailable');
    await open('/checkout');
    main().querySelectorAll<HTMLInputElement>('input[name="paymentMethod"]')[1].click();
    await settle();
    await press('Place order and pay');

    expect(main().querySelector('app-pay-button [role="alert"]')?.textContent).toContain(
      "can't be reached right now",
    );
    expect(heading()).toBe('Waiting for your payment');
    expect(leave).not.toHaveBeenCalled();

    answers['POST payments/checkout'] = { checkoutUrl: 'https://pay.example/1' };
    await press('Pay now');
    expect(leave).toHaveBeenCalledOnce();
  });

  it('does not leave by itself when the customer comes back', async () => {
    await open('/checkout/payment/40');
    expect(heading()).toBe('Waiting for your payment');
    expect(started()).toEqual([]);
  });

  it('notices the payment while the customer waits', async () => {
    await open('/checkout/payment/40');
    expect(main().textContent).toContain('Checking your payment…');
    const before = loads();

    answers['GET orders/40'] = paid;
    await vi.waitFor(() => expect(heading()).toBe('Payment received'), 4500);
    expect(loads()).toBe(before + 1);
    expect(main().querySelector('app-pay-button')).toBeNull();
  }, 10_000);

  it('offers another try after a refusal', async () => {
    answers['GET orders/40'] = { ...waiting, onlinePayment: 'Failed' };
    await open('/checkout/payment/40');
    expect(heading()).toBe("The payment didn't go through");
    expect(main().textContent).toContain('or the order is cancelled');

    await press('Pay now');
    expect(leave).toHaveBeenCalledOnce();
  });

  it('shows what happened meanwhile', async () => {
    await open('/checkout/payment/40');
    answers['POST payments/checkout'] = new ApiError(409, 'order_not_payable');
    answers['GET orders/40'] = { ...waiting, status: 'Cancelled', payBefore: null };
    await press('Pay now');

    expect(heading()).toBe('This order was cancelled');
    expect(main().querySelector('app-pay-button')).toBeNull();
  });

  it('can be used again after going back in the browser', async () => {
    await open('/checkout/payment/40');
    await press('Pay now');
    await press('Pay now');
    expect(leave).toHaveBeenCalledOnce();

    // The browser shows the page as it was left.
    window.dispatchEvent(Object.assign(new Event('pageshow'), { persisted: true }));
    await settle();
    await press('Pay now');
    expect(leave).toHaveBeenCalledTimes(2);
  });

  it('can start from the order too', async () => {
    await open('/account/orders/40');
    expect(main().querySelector('.notice')?.textContent).toContain('Waiting for your payment');
    await press('Pay now');
    expect(leave).toHaveBeenCalledOnce();
  });

  it('shows refunds in the order, except refused ones', async () => {
    const refund = { amount: 60, status: 'Completed', createdAt: '2027-01-02T10:00:00Z' };
    answers['GET orders/40'] = {
      ...paid,
      refunds: [refund, { ...refund, amount: 33, status: 'Failed' }],
    };
    await open('/account/orders/40');

    const text = main()
      .querySelector('[aria-labelledby="price-heading"]')
      ?.textContent.replace(/\s+/g, ' ');
    expect(text).toContain('Refunded: EGP 60');
    expect(text).not.toContain('EGP 33');
  });
});
