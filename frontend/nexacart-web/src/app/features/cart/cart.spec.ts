import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { SessionService } from '../../core/auth/services/session.service';
import { Cart, CartItem, CartMergeChange } from '../../core/cart/cart.models';
import { CartService } from '../../core/cart/cart.service';
import { StoreProduct } from '../../core/catalog/store.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { customer, loginAs } from '../../testing/users';
import { answerQuestion, shownToasts } from '../../testing/controls';

const item = (id: number, changes: Partial<CartItem> = {}): CartItem => ({
  id,
  variantId: id + 10,
  sku: `SKU-${id}`,
  product: { id, name: `Product ${id}`, nameAr: null, slug: `product-${id}` },
  image: null,
  attributes: [{ attributeId: 1, name: 'Color', nameAr: 'اللون', value: 'Black', valueAr: 'أسود' }],
  price: 100,
  compareAtPrice: null,
  quantity: 2,
  maxQuantity: 5,
  lineTotal: 200,
  problem: null,
  ...changes,
});

const cartOf = (...items: CartItem[]): Cart => ({
  items,
  itemCount: items.reduce((sum, { quantity }) => sum + quantity, 0),
  subtotal: items.reduce((sum, { lineTotal }) => sum + lineTotal, 0),
  canCheckout: items.length > 0 && items.every(({ problem }) => problem === null),
  coupon: null,
});

const mug: StoreProduct = {
  rating: null,
  reviewCount: 0,
  id: 5,
  name: 'Mug',
  nameAr: null,
  slug: 'mug',
  description: null,
  descriptionAr: null,
  metaTitle: null,
  metaDescription: null,
  brand: null,
  categories: [],
  images: [],
  variants: [
    {
      id: 21,
      sku: 'MUG',
      price: 80,
      compareAtPrice: null,
      attributes: [],
      stock: 'LowStock',
      quantityLeft: 3,
    },
  ],
};

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('cart', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  /** By method and path. An error is thrown, and an Observable is used as it is. */
  let answers: Record<string, unknown>;
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    answers = {
      'GET cart': cartOf(item(1), item(2, { quantity: 1, lineTotal: 100 })),
      'GET products/slug/mug': mug,
      'GET products/5/reviews': { items: [], page: 1, totalPages: 0, totalCount: 0 },
      'GET products/5/related': [],
      'POST auth/login': loginAs(customer),
      'POST auth/logout': undefined,
      'POST cart/merge': { cart: cartOf(item(7)), changes: [] },
    };
    const answer =
      (method: string): Call =>
      (path, body) => {
        const call = `${method} ${path.join('/')}`;
        calls.push(method === 'GET' || !body ? call : `${call} ${JSON.stringify(body)}`);
        const result = answers[call];
        return result instanceof Observable
          ? result
          : result instanceof Error
            ? throwError(() => result)
            : of(result);
      };

    // The test browser has no modal dialogs.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
    HTMLDialogElement.prototype.close = function (value?: string) {
      this.returnValue = value ?? '';
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get: answer('GET'),
            post: answer('POST'),
            put: answer('PUT'),
            delete: answer('DELETE'),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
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

  const signIn = () =>
    TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
  const url = () => TestBed.inject(Router).url;
  const text = (selector: string) =>
    page.querySelector(selector)?.textContent.replace(/\s+/g, ' ').trim();
  const cartCalls = () => calls.filter((call) => call.includes(' cart'));
  const rows = () => [...page.querySelectorAll<HTMLElement>('main li:not(.p-steps-item)')];
  const quantities = () => [
    ...page.querySelectorAll<HTMLInputElement>('main input[name="quantity"]'),
  ];
  const badge = () => text('header .count') ?? null;

  async function press(label: string, within: Element = page): Promise<void> {
    [...within.querySelectorAll<HTMLElement>(':is(a, button)')]
      .find((element) => element.textContent.trim() === label)!
      .click();
    await settle();
  }

  /** Presses an arrow key in the field of a quantity. */
  async function step(field: HTMLInputElement, key: 'ArrowUp' | 'ArrowDown', times = 1) {
    for (let i = 0; i < times; i++) {
      field.dispatchEvent(new KeyboardEvent('keydown', { key }));
    }
    await settle();
  }

  describe('button on a card', () => {
    const cards = (...variantIds: (number | null)[]) => ({
      page: 1,
      totalPages: 1,
      totalCount: variantIds.length,
      items: variantIds.map((variantId, index) => ({
        id: index + 1,
        name: `Product ${index + 1}`,
        nameAr: null,
        slug: `product-${index + 1}`,
        image: null,
        brand: null,
        price: 100,
        maxPrice: 100,
        compareAtPrice: null,
        inStock: index < 2,
        variantId,
        rating: null,
        reviewCount: 0,
      })),
    });
    const button = () => page.querySelector<HTMLElement>('app-quick-add button')!;

    beforeEach(async () => {
      answers['GET categories'] = [];
      answers['GET brands'] = [];
      answers['GET products'] = cards(11, null, 13);
      await open('/products');
    });

    it('adds a product with one variant', async () => {
      answers['POST cart/items'] = cartOf(item(1, { quantity: 1 }));
      expect(button().getAttribute('aria-label')).toBe('Add Product 1 to the cart');
      button().click();
      await settle();

      expect(cartCalls().at(-1)).toBe('POST cart/items {"variantId":11,"quantity":1}');
      expect(shownToasts()).toEqual(['Added to your cart.']);
      expect(badge()).toBe('1');
    });

    it('says why a product can not be added', async () => {
      answers['POST cart/items'] = new ApiError(409, 'insufficient_stock');
      button().click();
      await settle();

      expect(shownToasts()[0]).toContain("There aren't that many left");
    });

    it('leads to the choices of the others, and leaves out what is sold out', () => {
      const actions = [...page.querySelectorAll('app-quick-add')];
      expect(actions).toHaveLength(2);
      expect(actions[1].querySelector('a')?.getAttribute('href')).toBe('/products/product-2');
      expect(actions[1].querySelector('a')?.getAttribute('aria-label')).toBe(
        'Choose the options of Product 2',
      );
    });
  });

  describe('page', () => {
    it('shows the items and the total', async () => {
      await open('/cart');

      expect(rows()).toHaveLength(2);
      expect(rows()[0].textContent).toContain('Product 1');
      expect(text('main .total')).toBe('Total EGP 200');
      expect(rows()[0].querySelector('a')?.getAttribute('href')).toBe('/products/product-1');
      expect(quantities()[0].value).toBe('2');
      expect(quantities()[0].getAttribute('aria-valuemax')).toBe('5');
      expect(text('app-checkout-steps [aria-current="step"]')).toBe('1Cart');
      expect(text('.subtotal')).toBe('SubtotalEGP 300');
      expect(page.querySelector('.summary a')?.getAttribute('href')).toBe('/checkout');
      expect(badge()).toBe('3');
      expect(page.querySelector('header a[href="/cart"]')?.getAttribute('aria-label')).toBe(
        'Cart, items: 3',
      );
      expect(cartCalls()).toEqual(['GET cart']);
    });

    it('gets fresh prices on every visit', async () => {
      await open('/products/mug');
      await harness.navigateByUrl('/cart');
      await settle();

      expect(cartCalls()).toEqual(['GET cart', 'GET cart']);
    });

    it('changes a quantity', async () => {
      const first = new Subject<Cart>();
      answers['PUT cart/items/1'] = first;
      await open('/cart');
      await step(quantities()[0], 'ArrowUp');
      expect(cartCalls().at(-1)).toBe('PUT cart/items/1 {"quantity":3}');
      // The customer goes on before the answer is there. That waits for its turn.
      answers['PUT cart/items/1'] = cartOf(item(1, { quantity: 4, lineTotal: 400 }));
      await step(quantities()[0], 'ArrowUp');
      expect(cartCalls().at(-1)).toBe('PUT cart/items/1 {"quantity":3}');
      first.next(cartOf(item(1, { quantity: 3, lineTotal: 300 })));
      first.complete();
      await settle();

      expect(cartCalls().at(-1)).toBe('PUT cart/items/1 {"quantity":4}');
      expect(quantities()[0].value).toBe('4');
      expect(text('.subtotal')).toBe('SubtotalEGP 400');
      expect(badge()).toBe('4');
    });

    it('goes back to the saved quantity when the new one is refused', async () => {
      const refusal = new Subject<Cart>();
      answers['PUT cart/items/1'] = refusal;
      await open('/cart');
      await step(quantities()[0], 'ArrowUp');
      expect(quantities()[0].value).toBe('3');
      refusal.error(new ApiError(409, 'insufficient_stock'));
      await settle();

      expect(text('main p-message')).toContain("There aren't that many left");
      expect(quantities()[0].value).toBe('2');
      expect(cartCalls().at(-1)).toBe('GET cart');
    });

    it('removes one item, or all of them after a question', async () => {
      answers['DELETE cart/items/1'] = cartOf(item(2));
      await open('/cart');
      await press('Remove', rows()[0]);
      expect(rows()).toHaveLength(1);
      expect(document.activeElement).toBe(page.querySelector('main h1'));

      await press('Empty the cart', page.querySelector('.summary')!);
      await answerQuestion(false);
      await settle();
      expect(rows()).toHaveLength(1);

      await press('Empty the cart', page.querySelector('.summary')!);
      await answerQuestion(true);
      await settle();
      expect(cartCalls().at(-1)).toBe('DELETE cart');
      expect(page.textContent).toContain('Your cart is empty.');
      expect(badge()).toBeNull();
    });

    it('explains what can not be ordered', async () => {
      answers['GET cart'] = cartOf(
        item(1, { problem: 'Unavailable', maxQuantity: 0 }),
        item(2, { problem: 'OutOfStock', maxQuantity: 0 }),
        item(3, { problem: 'NotEnoughStock', maxQuantity: 1 }),
      );
      await open('/cart');

      expect(rows().map((row) => row.querySelector('.problem')?.textContent.trim())).toEqual([
        'No longer sold',
        'Out of stock',
        'Only 1 left. Choose a smaller quantity.',
      ]);
      expect(rows()[0].querySelector('a')).toBeNull();
      // Only the last one can be repaired. It still shows what is in the cart.
      expect(quantities()).toHaveLength(1);
      await step(quantities()[0], 'ArrowUp');
      expect(quantities()[0].value).toBe('2');
      expect(cartCalls()).toEqual(['GET cart']);
      expect(page.querySelector('a[href="/checkout"]')).toBeNull();
      expect(text('.summary .problem')).toContain("can't be ordered");
    });

    it('can be loaded again after a failure', async () => {
      const cart = answers['GET cart'];
      answers['GET cart'] = new ApiError(0, 'network_error');
      await open('/cart');
      expect(text('main [role="alert"]')).toContain("Can't reach the server");

      answers['GET cart'] = cart;
      await press('Try again');
      expect(rows()).toHaveLength(2);
    });

    describe('coupon', () => {
      const half = { code: 'HALF', problem: null, discount: 150, freeShipping: false } as const;
      const items = [item(1), item(2, { quantity: 1, lineTotal: 100 })];

      async function apply(code: string): Promise<void> {
        const field = page.querySelector<HTMLInputElement>('input[name="code"]')!;
        field.value = code;
        field.dispatchEvent(new Event('input'));
        await press('Apply');
      }

      it('is applied and removed', async () => {
        answers['PUT cart/coupon'] = { ...cartOf(...items), coupon: half };
        answers['DELETE cart/coupon'] = cartOf(...items);
        await open('/cart');
        await apply(' half ');

        expect(cartCalls().at(-1)).toBe('PUT cart/coupon {"code":"half"}');
        expect(
          [...page.querySelectorAll('.summary .line')].map((line) =>
            line.textContent.replace(/\s+/g, ' '),
          ),
        ).toEqual(['Items3', 'SubtotalEGP 300', 'Discount-EGP 150', 'After the discountEGP 150']);
        expect(text('app-coupon-box .code')).toBe('HALF');
        expect(document.activeElement).toBe(page.querySelector('app-coupon-box h3'));

        await press('Remove', page.querySelector('app-coupon-box')!);
        expect(cartCalls().at(-1)).toBe('DELETE cart/coupon');
        expect(page.querySelector<HTMLInputElement>('input[name="code"]')!.value).toBe('');
        expect(text('.summary')).not.toContain('Discount');
      });

      it('says why it was refused beside the field', async () => {
        answers['PUT cart/coupon'] = new ApiError(422, 'coupon_expired');
        await open('/cart');
        await apply('');
        expect(text('#code-error')).toBe('Fill in this field.');
        await apply('OLD');

        expect(text('#code-error')).toBe('This coupon has expired.');
        expect(document.activeElement).toBe(page.querySelector('input[name="code"]'));

        answers['PUT cart/coupon'] = new ApiError(0, 'network_error');
        await apply('OLD');
        expect(text('app-coupon-box [role="alert"]')).toContain("Can't reach the server");
      });

      it('explains when it stopped working', async () => {
        answers['GET cart'] = {
          ...cartOf(...items),
          coupon: { ...half, problem: 'MinimumNotReached', discount: 0 },
        };
        await open('/cart');

        expect(text('app-coupon-box .problem')).toBe(
          'Your products cost too little for this coupon. Remove it to order without it.',
        );
        expect(text('.summary')).not.toContain('After the discount');
      });
    });

    it('asks guests to sign in before the checkout', async () => {
      await open('/cart');
      await press('Checkout');

      expect(url()).toBe('/login?returnUrl=%2Fcheckout');
    });
  });

  describe('adding a product', () => {
    it('offers what is left, and shows the result', async () => {
      answers['POST cart/items'] = cartOf(item(1, { quantity: 3 }));
      await open('/products/mug');
      const quantity = quantities()[0];
      expect(quantity.getAttribute('aria-valuemax')).toBe('3');

      // Once more than there are.
      await step(quantity, 'ArrowUp', 3);
      expect(quantity.value).toBe('3');
      await press('Add to cart');

      expect(cartCalls().at(-1)).toBe('POST cart/items {"variantId":21,"quantity":3}');
      expect(shownToasts()).toEqual(['Added to your cart.']);
      expect(badge()).toBe('3');
    });

    it('says why it was refused', async () => {
      answers['POST cart/items'] = new ApiError(422, 'cart_quantity_limit');
      await open('/products/mug');
      await press('Add to cart');

      expect(text('app-add-to-cart [role="alert"]')).toContain('up to 10 of the same item');
      expect(page.querySelector('.added')).toBeNull();
    });

    it('is not possible when it is sold out', async () => {
      answers['GET products/slug/mug'] = {
        ...mug,
        variants: [{ ...mug.variants[0], stock: 'OutOfStock', quantityLeft: null }],
      };
      await open('/products/mug');

      expect(page.querySelector('app-add-to-cart button')).toBeNull();
    });
  });

  describe('signing in and out', () => {
    it('merges the carts once, and says what did not fit', async () => {
      const change: CartMergeChange = {
        ...item(8),
        requested: 5,
        quantity: 3,
        reason: 'NotEnoughStock',
      };
      answers['POST cart/merge'] = { cart: cartOf(item(7), item(8)), changes: [change] };
      await open('/products/mug');
      expect(badge()).toBe('3');

      await signIn();
      await settle();
      expect(cartCalls()).toEqual(['GET cart', 'POST cart/merge']);
      expect(badge()).toBe('4');
      expect(text('app-cart-changes li')).toBe(
        'Product 8 · Black – fewer are left, so your cart has 3',
      );

      // The page only reads the cart, and the message stays until it is read.
      await harness.navigateByUrl('/cart');
      await settle();
      expect(cartCalls().at(-1)).toBe('GET cart');
      await press('OK');
      expect(page.querySelector('app-cart-changes li')).toBeNull();
    });

    it('tries the merge again when it failed', async () => {
      answers['POST cart/merge'] = new ApiError(0, 'network_error');
      await open('/cart');
      await signIn();
      await settle();

      answers['POST cart/merge'] = { cart: cartOf(item(7)), changes: [] };
      await press('Try again');
      expect(cartCalls()).toEqual(['GET cart', 'POST cart/merge', 'POST cart/merge']);
      expect(badge()).toBe('2');
    });

    it('forgets the cart of the customer who signs out', async () => {
      await open('/products/mug');
      await signIn();
      await settle();
      expect(badge()).toBe('2');

      answers['GET cart'] = cartOf();
      await TestBed.inject(SessionService).logout();
      await settle();
      expect(badge()).toBeNull();
    });

    it('ignores an answer that belongs to somebody else', async () => {
      await open('/products/mug');
      const slow = new Subject<Cart>();
      answers['POST cart/items'] = slow;
      const adding = TestBed.inject(CartService).add(21, 1);
      await settle();
      await signIn();
      await settle();
      // The merge waits, so it takes along what was just added.
      expect(cartCalls().at(-1)).toContain('POST cart/items');

      slow.next(cartOf(item(1, { quantity: 9 })));
      slow.complete();
      await adding;
      expect(TestBed.inject(CartService).cart()).toBeNull();
      await settle();
      expect(cartCalls().at(-1)).toBe('POST cart/merge');
      expect(badge()).toBe('2');
    });
  });
});
