import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { StoreProductSummary } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { customer, loginAs } from '../../../testing/users';
import { shownToasts } from '../../../testing/controls';

const product = (id: number, changes: Partial<StoreProductSummary> = {}): StoreProductSummary => ({
  id,
  name: `Product ${id}`,
  nameAr: null,
  slug: `product-${id}`,
  image: null,
  brand: null,
  price: 100,
  maxPrice: 100,
  compareAtPrice: null,
  inStock: true,
  variantId: id + 10,
  rating: null,
  reviewCount: 0,
  ...changes,
});
const pageOf = (items: readonly StoreProductSummary[], page = 1, totalPages = 1) => ({
  items,
  page,
  pageSize: 20,
  totalCount: items.length + (totalPages - 1) * 20,
  totalPages,
});
const cart = { items: [], itemCount: 1, subtotal: 100, canCheckout: true };

type Query = Record<string, unknown>;

describe('wishlist', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  /** By method and path. An error is thrown. */
  let answers: Record<string, unknown>;
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    answers = {
      'GET cart': cart,
      'GET categories': [],
      'GET brands': [],
      'GET products': pageOf([product(1), product(2)]),
      'GET wishlist/ids': [2],
      'GET wishlist': pageOf([
        product(2),
        product(3, { variantId: null }),
        product(4, { inStock: false }),
      ]),
      'POST auth/login': loginAs(customer),
      'POST cart/merge': { cart, changes: [] },
      'POST cart/items': cart,
    };
    const answer =
      (method: string) =>
      (path: readonly (string | number)[], extra?: Query): Observable<unknown> => {
        const call = `${method} ${path.join('/')}`;
        calls.push(path[0] === 'wishlist' && extra ? `${call} ${JSON.stringify(extra)}` : call);
        const result = answers[call];
        return result instanceof Error ? throwError(() => result) : of(result);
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

  const signIn = () =>
    TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const hearts = () => [...page.querySelectorAll<HTMLElement>('app-save-button button')];
  const pressed = () => hearts().map((heart) => heart.getAttribute('aria-pressed'));
  const cards = () => [...page.querySelectorAll<HTMLElement>('main article')];
  const actionsOf = (card: Element) =>
    [...card.querySelectorAll('.actions :is(a, button)')].map((action) =>
      action.textContent.trim(),
    );
  const changes = () => calls.filter((call) => /^(PUT|DELETE|POST cart\/items)/.test(call));

  async function press(label: string, within: Element = page): Promise<void> {
    [...within.querySelectorAll<HTMLElement>(':is(a, button)')]
      .find((element) => element.textContent.trim() === label)!
      .click();
    await settle();
  }

  async function pressHeart(index: number): Promise<void> {
    hearts()[index].click();
    await settle();
  }

  describe('button', () => {
    it('marks the saved products, and changes them', async () => {
      await signIn();
      await open('/products');
      expect(pressed()).toEqual(['false', 'true']);
      expect(hearts()[0].getAttribute('aria-label')).toBe('Save Product 1 to wishlist');

      await pressHeart(0);
      await pressHeart(1);

      expect(pressed()).toEqual(['true', 'false']);
      expect(changes()).toEqual(['PUT wishlist/1', 'DELETE wishlist/2']);
    });

    it('takes the change back when it fails, and says why', async () => {
      answers['PUT wishlist/1'] = new ApiError(422, 'wishlist_full');
      await signIn();
      await open('/products');
      await pressHeart(0);

      expect(pressed()).toEqual(['false', 'true']);
      expect(cards()[0].querySelector('[role="alert"]')?.textContent).toContain('full');
    });

    it('asks guests to sign in, and brings them back', async () => {
      await open('/products?sort=price-asc');
      expect(calls).not.toContain('GET wishlist/ids');
      await pressHeart(0);

      expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Fproducts%3Fsort%3Dprice-asc');
      expect(changes()).toEqual([]);
    });

    it('forgets the products of the customer who signs out', async () => {
      await signIn();
      await open('/products');
      await TestBed.inject(SessionService).logout();
      await settle();

      expect(pressed()).toEqual(['false', 'false']);
    });

    it('still works when the saved products can not be loaded', async () => {
      answers['GET wishlist/ids'] = new ApiError(0, 'network_error');
      await signIn();
      await open('/products');
      await pressHeart(1);

      expect(pressed()).toEqual(['false', 'true']);
      expect(changes()).toEqual(['PUT wishlist/2']);
    });
  });

  describe('page', () => {
    beforeEach(signIn);

    it('offers what is possible with each product', async () => {
      await open('/account/wishlist');

      expect(cards().map(actionsOf)).toEqual([
        ['Move to cart', 'Remove'],
        ['Choose options', 'Remove'],
        ['Remove'],
      ]);
      expect(cards()[1].querySelector('.actions a')?.getAttribute('href')).toBe(
        '/products/product-3',
      );
      expect(hearts()).toHaveLength(0);
    });

    it('moves a product to the cart', async () => {
      await open('/account/wishlist');
      answers['GET wishlist'] = pageOf([]);
      await press('Move to cart');

      expect(changes()).toEqual(['POST cart/items', 'DELETE wishlist/2']);
      expect(shownToasts()).toEqual(['Added to your cart.']);
      expect(document.activeElement).toBe(page.querySelector('main h1'));
      expect(page.querySelector('main')?.textContent).toContain("haven't saved any products");
    });

    it('keeps a product that did not fit in the cart', async () => {
      answers['POST cart/items'] = new ApiError(409, 'insufficient_stock');
      await open('/account/wishlist');
      await press('Move to cart');

      expect(changes()).toEqual(['POST cart/items']);
      expect(page.querySelector('main .alert')?.textContent).toContain("aren't that many left");
      expect(shownToasts()).toEqual([]);
      expect(cards()).toHaveLength(3);
    });

    it('goes back a page after the last product of this one is removed', async () => {
      answers['GET wishlist'] = pageOf([product(2)], 2, 2);
      await open('/account/wishlist?page=2');
      await press('Remove', cards()[0]);

      expect(changes()).toEqual(['DELETE wishlist/2']);
      expect(TestBed.inject(Router).url).toBe('/account/wishlist?page=1');
      expect(calls.at(-1)).toBe('GET wishlist {"page":1}');
    });

    it('can be loaded again after a failure', async () => {
      const list = answers['GET wishlist'];
      answers['GET wishlist'] = new ApiError(0, 'network_error');
      await open('/account/wishlist');
      expect(cards()).toHaveLength(0);

      answers['GET wishlist'] = list;
      await press('Try again');
      expect(cards()).toHaveLength(3);
    });
  });
});
