import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiHeaders, ApiQuery, ApiService } from '../../core/api/services/api.service';
import { SessionService } from '../../core/auth/services/session.service';
import { Cart, CartItem } from '../../core/cart/cart.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { Order, OrderPreview, OrderSummary } from '../../core/orders/order.models';
import { Address } from '../../core/shipping/address.models';
import { customer, loginAs } from '../../testing/users';
import { controlOf, shownToasts } from '../../testing/controls';

const cairo = { id: 1, nameEn: 'Cairo', nameAr: 'القاهرة' };

const home: Address = {
  id: 5,
  recipientName: 'Sara Ali',
  phoneNumber: '+201012345678',
  governorate: cairo,
  city: 'Nasr City',
  street: 'Makram Ebeid',
  buildingNumber: '12',
  additionalDetails: null,
  isDefault: true,
};
const work: Address = { ...home, id: 6, street: 'Tahrir', isDefault: false };

const shirt: CartItem = {
  id: 1,
  variantId: 11,
  sku: 'SHIRT-S',
  product: { id: 1, name: 'Shirt', nameAr: null, slug: 'shirt' },
  image: null,
  attributes: [{ attributeId: 1, name: 'Size', nameAr: null, value: 'S', valueAr: null }],
  price: 100,
  compareAtPrice: null,
  quantity: 2,
  maxQuantity: 5,
  lineTotal: 200,
  problem: null,
};
const cart: Cart = { items: [shirt], itemCount: 2, subtotal: 200, canCheckout: true, coupon: null };
const empty: Cart = { items: [], itemCount: 0, subtotal: 0, canCheckout: false, coupon: null };

const costing = (shippingFee: number): OrderPreview => ({
  cart,
  paymentMethods: ['CashOnDelivery'],
  price: {
    subtotal: 200,
    discountTotal: 0,
    shippingFee,
    taxTotal: 31.93,
    grandTotal: 200 + shippingFee,
  },
});

const order: Order = {
  id: 40,
  number: '270101-048213',
  status: 'Confirmed',
  paymentMethod: 'CashOnDelivery',
  subtotal: 200,
  discountTotal: 0,
  couponCode: null,
  shippingFee: 0,
  taxTotal: 24.56,
  grandTotal: 200,
  createdAt: '2027-01-01T10:00:00Z',
  items: [
    {
      id: 1,
      variantId: 11,
      sku: 'SHIRT-S',
      productName: 'Shirt',
      productNameAr: 'قميص',
      variantDescription: 'Size: S',
      variantDescriptionAr: 'المقاس: S',
      slug: null,
      image: null,
      unitPrice: 100,
      quantity: 2,
      lineTotal: 200,
      returnableQuantity: 0,
    },
  ],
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
  shipment: { carrierName: 'Fast', trackingNumber: 'F-1' },
  canCancel: true,
  payBefore: null,
  onlinePayment: null,
  returnBefore: null,
  refunds: [],
  history: [
    { status: 'Pending', createdAt: '2027-01-01T10:00:00Z' },
    { status: 'Confirmed', createdAt: '2027-01-01T11:00:00Z' },
  ],
};

const summary: OrderSummary = { ...order, itemCount: 2 };

describe('checkout and orders', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  /** By method, path and query. An error is thrown, and an Observable is used as it is. */
  let answers: Record<string, unknown>;
  let calls: string[];
  let keys: (string | undefined)[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    keys = [];
    answers = {
      'POST auth/login': loginAs(customer),
      'POST cart/merge': { cart, changes: [] },
      'GET cart': cart,
      'GET addresses': [home, work],
      'GET governorates': [cairo],
      'GET wishlist/product-ids': [],
      'GET orders/preview?addressId=5': costing(60),
      'GET orders/preview?addressId=6': costing(75.5),
      'POST orders': order,
      'GET orders/40': order,
      'GET orders/my-orders?page=1': { items: [summary], page: 1, totalCount: 21, totalPages: 2 },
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
        {
          provide: ApiService,
          useValue: {
            get: (path: Path, query?: ApiQuery) =>
              answer(
                `GET ${path.join('/')}` +
                  (query ? `?${new URLSearchParams(query as Record<string, string>)}` : ''),
              ),
            post: (path: Path, body?: unknown, headers?: ApiHeaders) => {
              if (path[0] === 'orders') {
                keys.push(headers?.['Idempotency-Key']);
              }
              return answer(`POST ${path.join('/')}`, body);
            },
            put: (path: Path, body?: unknown) => answer(`PUT ${path.join('/')}`, body),
            delete: (path: Path) => answer(`DELETE ${path.join('/')}`),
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

  const url = () => TestBed.inject(Router).url;
  const main = () => page.querySelector('app-storefront-layout main')!;
  const text = (selector: string) =>
    main().querySelector(selector)?.textContent.replace(/\s+/g, ' ').trim();
  const radios = () => [...main().querySelectorAll<HTMLInputElement>('input[name="addressId"]')];
  const submitButton = () => main().querySelector<HTMLButtonElement>('button[form]')!;
  const placed = () => calls.filter((call) => call.startsWith('POST orders'));

  async function press(label: string): Promise<void> {
    [...main().querySelectorAll<HTMLElement>(':is(a, button)')]
      .find((element) => element.textContent.trim() === label)!
      .click();
    await settle();
  }

  function fill(name: string, value: string): void {
    const field = controlOf(main(), name)!;
    field.value = value;
    field.dispatchEvent(new Event(field.tagName === 'SELECT' ? 'change' : 'input'));
  }

  it('orders the cart to the default address', async () => {
    await open('/checkout');
    expect(radios().map(({ checked }) => checked)).toEqual([true, false]);
    expect(text('app-checkout-steps [aria-current="step"]')).toBe('2Address and payment');
    expect(text('.summary li')).toBe('Shirt · S Quantity: 2EGP 200');
    expect(text('app-price-breakdown .total')).toBe('TotalEGP 260');

    answers['POST cart/merge'] = answers['GET cart'] = empty;
    await press('Place order');

    expect(placed()).toEqual([
      'POST orders {"addressId":5,"paymentMethod":"CashOnDelivery","expectedTotal":260}',
    ]);
    expect(keys[0]).toMatch(/^[0-9a-f-]{36}$/);
    expect(url()).toBe('/checkout/done/40');
    expect(main().textContent).toContain('270101-048213');
    expect(text('app-order-placed')).toContain('Have EGP 200 ready');
    expect(page.querySelector('header .count')).toBeNull();
  });

  it('leads back to the cart, also with the keyboard', async () => {
    await open('/checkout');
    const back = main().querySelector<HTMLElement>('app-checkout-steps a[href="/cart"]')!;
    expect(main().querySelectorAll('app-checkout-steps a[href]')).toHaveLength(1);
    back.dispatchEvent(new KeyboardEvent('keydown', { code: 'Enter' }));
    await settle();

    expect(url()).toBe('/cart');
  });

  it('calculates the price for the chosen address', async () => {
    await open('/checkout');
    radios()[1].click();
    await settle();

    expect(text('app-price-breakdown .total')).toBe('TotalEGP 275.50');
    await press('Place order');
    expect(placed()[0]).toContain(
      '"addressId":6,"paymentMethod":"CashOnDelivery","expectedTotal":275.5',
    );
  });

  it('sends one order at a time', async () => {
    const slow = new Subject<Order>();
    answers['POST orders'] = slow;
    await open('/checkout');
    submitButton().click();
    main()
      .querySelector('form')!
      .dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();

    expect(placed()).toHaveLength(1);
    expect(submitButton().disabled).toBe(true);
  });

  it('tries again with the same key when the answer was lost', async () => {
    answers['POST orders'] = new ApiError(0, 'network_error');
    await open('/checkout');
    // The order was placed, so the cart is empty by now.
    answers['GET cart'] = empty;
    await press('Place order');
    expect(text('.refusal')).toContain("Can't reach the server");

    answers['POST orders'] = order;
    await press('Place order');
    expect(keys).toHaveLength(2);
    expect(keys[0]).toBe(keys[1]);
    expect(url()).toBe('/checkout/done/40');
  });

  it('shows the new total when it changed', async () => {
    answers['POST orders'] = new ApiError(409, 'total_changed');
    await open('/checkout');
    answers['GET orders/preview?addressId=5'] = costing(90);
    await press('Place order');

    expect(text('.refusal')).toContain('The total has changed');
    expect(text('app-price-breakdown .total')).toBe('TotalEGP 290');
    expect(submitButton().disabled).toBe(false);
  });

  it('takes a coupon off the price', async () => {
    const coupon = { code: 'TEN', problem: null, discount: 10, freeShipping: false };
    await open('/checkout');
    answers['PUT cart/coupon'] = { ...cart, coupon };
    answers['GET orders/preview?addressId=5'] = {
      cart: { ...cart, coupon },
      price: { ...costing(60).price, discountTotal: 10, grandTotal: 250 },
    };
    fill('code', 'ten');
    await press('Apply');

    expect(text('app-price-breakdown .discount')).toBe('Coupon TEN-EGP 10');
    // The coupon has its own form, and must not send the order.
    expect(placed()).toEqual([]);
    await press('Place order');
    expect(placed()[0]).toContain('"expectedTotal":250');
  });

  it('does not order with a coupon that stopped working', async () => {
    const coupon = { code: 'TEN', problem: 'UsedUp', discount: 0, freeShipping: false };
    await open('/checkout');
    answers['POST orders'] = new ApiError(422, 'coupon_used_up');
    answers['GET cart'] = { ...cart, coupon };
    answers['GET orders/preview?addressId=5'] = { ...costing(60), cart: { ...cart, coupon } };
    await press('Place order');

    expect(text('.refusal')).toBe('This coupon has been used up.');
    expect(text('app-coupon-box .problem')).toContain('Remove it to order without it.');
    expect(main().querySelector('app-price-breakdown .discount')).toBeNull();
    expect(submitButton().disabled).toBe(true);

    answers['DELETE cart/coupon'] = cart;
    answers['GET orders/preview?addressId=5'] = costing(60);
    await press('Remove');
    expect(submitButton().disabled).toBe(false);
  });

  it('says where the store does not deliver', async () => {
    answers['GET orders/preview?addressId=5'] = new ApiError(422, 'no_delivery');
    await open('/checkout');
    expect(text('.result')).toContain("We don't deliver to this governorate yet");
    expect(submitButton().disabled).toBe(true);
    expect(main().querySelectorAll('.summary li')).toHaveLength(1);

    radios()[1].click();
    await settle();
    expect(submitButton().disabled).toBe(false);
  });

  it('points at what can not be ordered', async () => {
    const problem: CartItem = { ...shirt, problem: 'NotEnoughStock', maxQuantity: 1 };
    answers['GET orders/preview?addressId=5'] = {
      cart: { ...cart, items: [problem], canCheckout: false },
      price: null,
    };
    await open('/checkout');

    expect(text('.summary li .problem')).toBe('Only 1 left. Choose a smaller quantity.');
    expect(text('.result')).toContain("can't be ordered");
    expect(submitButton().disabled).toBe(true);
  });

  it('asks for an address first when there is none', async () => {
    answers['GET addresses'] = [];
    answers['POST addresses'] = home;
    await open('/checkout');
    expect(radios()).toHaveLength(0);

    fill('governorateId', '1');
    fill('city', 'Nasr City');
    fill('street', 'Makram Ebeid');
    fill('buildingNumber', '12');
    await press('Save address');

    expect(radios().map(({ checked }) => checked)).toEqual([true]);
    expect(text('app-price-breakdown .total')).toBe('TotalEGP 260');
    expect(document.activeElement).toBe(main().querySelector('h1'));
  });

  it('chooses the address that was just added', async () => {
    answers['POST addresses'] = { ...work, id: 7 };
    answers['GET orders/preview?addressId=7'] = costing(80);
    await open('/checkout');
    await press('Add an address');
    await press('Cancel');
    expect(radios()).toHaveLength(2);

    await press('Add an address');
    fill('governorateId', '1');
    fill('city', 'Nasr City');
    fill('street', 'Tahrir');
    fill('buildingNumber', '1');
    await press('Save address');
    expect(radios().map(({ checked }) => checked)).toEqual([false, false, true]);
    expect(text('app-price-breakdown .total')).toBe('TotalEGP 280');
  });

  it('has nothing to order with an empty cart', async () => {
    answers['POST cart/merge'] = { cart: empty, changes: [] };
    answers['GET cart'] = empty;
    answers['GET orders/preview?addressId=5'] = new ApiError(422, 'cart_empty');
    await open('/checkout');

    expect(main().textContent).toContain('Your cart is empty.');
    expect(main().querySelector('form')).toBeNull();
    expect(main().querySelector('a[href="/account/orders"]')).not.toBeNull();
  });

  it('lists the orders', async () => {
    await open('/account/orders');

    expect(text('.page li a')).toBe('Order 270101-048213');
    expect(text('.page li app-order-status')).toBe('Confirmed');
    expect(text('.page li .end .name')).toBe('EGP 200');
    expect(main().querySelector('.page li a')?.getAttribute('href')).toBe('/account/orders/40');
    expect(text('app-pager [aria-current="page"]')).toBe('1');
  });

  it('shows an order as it was placed, in both languages', async () => {
    await open('/account/orders/40');

    expect(text('app-order-items .name')).toBe('Shirt');
    // The product is gone.
    expect(main().querySelector('app-order-items a')).toBeNull();
    expect(text('app-shipment-lines')).toBe('Fast Tracking number: F-1');
    expect(text('app-price-breakdown')).toContain('DeliveryFree');
    expect(text('app-address-lines')).toContain('Nasr City, Cairo');
    expect(
      [...main().querySelectorAll('app-order-progress .name:not(.later)')].map((step) =>
        step.textContent.trim(),
      ),
    ).toEqual(['Waiting for confirmation', 'Confirmed']);
    expect(main().querySelectorAll('app-order-progress [role="listitem"]')).toHaveLength(5);
    expect(text('app-order-progress .later p, app-order-progress p.later')).toBe(
      'Being prepared (not yet)',
    );

    await TestBed.inject(I18nService).select('ar');
    await settle();
    expect(text('app-order-items .name')).toBe('قميص');
    expect(text('app-order-items .soft')).toBe('المقاس: S');
    expect(text('app-address-lines')).toContain('القاهرة');
  });

  it('shows the coupon that an order had', async () => {
    answers['GET orders/40'] = { ...order, couponCode: 'FREE' };
    await open('/account/orders/40');
    expect(text('app-price-breakdown .discount')).toBe('Coupon FREEFree delivery');

    answers['GET orders/40'] = { ...order, couponCode: 'TEN', discountTotal: 10.5 };
    await harness.navigateByUrl('/account/orders/40/invoice');
    await settle();
    const line = page.querySelector('app-invoice app-price-breakdown .discount');
    expect(line?.textContent.replace(/\s+/g, ' ').trim()).toBe('Coupon TEN-EGP 10.50');
  });

  it('explains when an order is not there', async () => {
    answers['GET orders/99'] = new ApiError(404, 'order_not_found');
    await open('/account/orders/99');

    expect(text('[role="alert"]')).toBe("We couldn't find this order.");
  });

  describe('after ordering', () => {
    beforeEach(() => {
      // The test browser has no modal dialogs.
      HTMLDialogElement.prototype.showModal = function () {
        this.open = true;
      };
      HTMLDialogElement.prototype.close = function () {
        this.open = false;
        this.dispatchEvent(new Event('close'));
      };
    });

    async function cancel(reason: string): Promise<void> {
      await press('Cancel the order');
      const field = main().querySelector<HTMLTextAreaElement>('textarea[name="reason"]')!;
      field.value = reason;
      field.dispatchEvent(new Event('input'));
      main()
        .querySelector('dialog form')!
        .dispatchEvent(new Event('submit', { cancelable: true }));
      await settle();
    }

    it('cancels the order', async () => {
      answers['POST orders/40/cancel'] = { ...order, status: 'Cancelled', canCancel: false };
      await open('/account/orders/40');
      await cancel(' Too slow ');

      expect(placed()).toEqual(['POST orders/40/cancel {"reason":"Too slow"}']);
      expect(text('app-order-status')).toBe('Cancelled');
      expect(shownToasts()).toEqual(['Your order was cancelled.']);
      expect(document.activeElement?.tagName).toBe('H1');
      const labels = [...main().querySelectorAll('app-order-page > .buttons > *')];
      expect(labels.map((element) => element.textContent.trim())).toEqual(['Order again']);
    });

    it('explains when it is too late to cancel', async () => {
      answers['POST orders/40/cancel'] = new ApiError(409, 'order_status_not_allowed');
      await open('/account/orders/40');
      await cancel('');
      expect(placed()).toEqual(['POST orders/40/cancel {"reason":null}']);
      expect(text('dialog p-message')).toContain('already preparing');

      answers['GET orders/40'] = { ...order, status: 'Processing', canCancel: false };
      await press('Keep it');
      expect(text('app-order-status')).toBe('Being prepared');
      expect(main().querySelector('.buttons [type="button"][severity="danger"]')).toBeNull();
      expect(main().textContent).not.toContain('Your order was cancelled.');
    });

    it('fills the cart again, and says what is missing', async () => {
      answers['POST orders/40/reorder'] = {
        cart,
        changes: [
          {
            variantId: 12,
            sku: 'MUG',
            product: { id: 2, name: 'Mug', nameAr: null, slug: 'mug' },
            attributes: [],
            requested: 1,
            quantity: 0,
            reason: 'OutOfStock',
          },
        ],
      };
      await open('/account/orders/40');
      await press('Order again');

      expect(url()).toBe('/cart');
      const changes = page.querySelector('app-cart-changes')!.textContent.replace(/\s+/g, ' ');
      expect(changes).toContain('products of your order');
      expect(changes).toContain('Mug – out of stock');
    });

    it('stays on the order when the cart can not be filled', async () => {
      answers['POST orders/40/reorder'] = new ApiError(0, 'network');
      await open('/account/orders/40');
      await press('Order again');

      expect(url()).toBe('/account/orders/40');
      expect(main().querySelector('app-order-page > p-message')).not.toBeNull();
    });
  });

  describe('invoice', () => {
    const invoice = () =>
      page.querySelector('app-invoice')!.textContent.replace(/\s+/g, ' ').trim();

    it('has the order without the menus around it', async () => {
      const print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
      await open('/account/orders/40/invoice');

      expect(page.querySelector('app-storefront-layout')).toBeNull();
      expect(document.title).toBe('Invoice 270101-048213 · NexaCart');
      for (const part of ['Nasr City', 'Shirt', 'Size: S', 'SHIRT-S', 'EGP 100', 'EGP 24.56']) {
        expect(invoice()).toContain(part);
      }
      expect(page.querySelector('.toolbar a')?.getAttribute('href')).toBe('/account/orders/40');

      page.querySelector<HTMLElement>('.toolbar button')!.click();
      expect(print).toHaveBeenCalledOnce();
    });

    it.each(['Pending', 'Cancelled', 'Returned'] as const)(
      'is not there for an order that is %s',
      async (status) => {
        answers['GET orders/40'] = { ...order, status };
        await open('/account/orders/40/invoice');

        expect(invoice()).toContain('This order has no invoice');
        expect(page.querySelector('.toolbar button')).toBeNull();
      },
    );
  });
});
