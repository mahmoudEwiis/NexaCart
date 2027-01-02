import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { Permission } from '../../core/auth/models/auth.models';
import { SessionService } from '../../core/auth/services/session.service';
import { StoreProduct } from '../../core/catalog/store.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { AdminReview, MyReview, Review } from '../../core/reviews/review.models';
import { customer, loginAs, productManager } from '../../testing/users';
import { answerQuestion, controlOf, shownToasts } from '../../testing/controls';

const shirt: StoreProduct = {
  id: '5',
  name: 'Shirt',
  nameAr: null,
  slug: 'shirt',
  description: null,
  descriptionAr: null,
  metaTitle: null,
  metaDescription: null,
  brand: null,
  categories: [],
  variants: [
    {
      id: '1',
      sku: 'SHIRT',
      price: 250,
      compareAtPrice: null,
      attributes: [],
      stock: 'InStock',
      quantityLeft: null,
    },
  ],
  images: [],
  rating: 4.5,
  reviewCount: 2,
};
const review = (id: string, changes: Partial<Review> = {}): Review => ({
  id,
  authorName: 'Mona',
  rating: 4,
  comment: `Comment ${id}`,
  createdAt: '2027-01-03T10:00:00Z',
  ...changes,
});
const pending: MyReview = {
  canReview: true,
  review: { rating: 4, comment: 'Soft', status: 'Pending', answer: null },
};
const written: AdminReview = {
  id: '9',
  product: { id: '5', name: 'Shirt', nameAr: null, slug: 'shirt', image: null },
  customerName: 'Sara Ali',
  orderId: '31',
  rating: 4,
  comment: 'Soft',
  status: 'Pending',
  answer: null,
  createdAt: '2027-01-03T10:00:00Z',
  version: 'v1',
};
const list = (items: readonly unknown[], totalPages = 1) => ({
  items,
  page: 1,
  totalPages,
  totalCount: items.length,
});

describe('reviews', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  let calls: string[];

  const PUBLIC = 'GET products/5/reviews?page=1&pageSize=10';
  const MINE = 'GET products/5/reviews/mine';

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    HTMLElement.prototype.scrollIntoView = vi.fn();
    answers = {
      'POST auth/login': loginAs(customer),
      'POST cart/merge': { cart: null, changes: [] },
      'GET wishlist/product-ids': [],
      'GET products/slug/shirt': shirt,
      'GET products/5/related': [],
      [PUBLIC]: list([review('2'), review('1', { comment: null })]),
      [MINE]: { canReview: true, review: null },
    };
    type Path = readonly (string | number)[];
    const answer = (method: string) => (path: Path, body?: object) => {
      const call = `${method} ${path.join('/')}`;
      const used = Object.entries(body ?? {}).filter(([, value]) => value !== undefined);
      const key = method === 'GET' && used.length ? `${call}?${new URLSearchParams(used)}` : call;
      calls.push(method !== 'GET' && body ? `${call} ${JSON.stringify(body)}` : key);
      const result = answers[key];
      return result instanceof Observable
        ? result
        : result instanceof Error
          ? throwError(() => result)
          : of(result);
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

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  async function open(url: string, signedIn = true): Promise<void> {
    if (signedIn) {
      await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
    }
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  const url = () => TestBed.inject(Router).url;
  const textOf = (selector: string) =>
    page.querySelector(selector)?.textContent.replace(/\s+/g, ' ').trim();
  const field = (name: string) => controlOf<HTMLInputElement>(page, name)!;
  const changes = () => calls.filter((call) => /^(POST|PUT|DELETE) (products|admin)/.test(call));

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
    field(name).dispatchEvent(new Event('change'));
  }

  async function submit(form: string): Promise<void> {
    page.querySelector(form)!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  }

  async function press(label: string): Promise<void> {
    [...page.querySelectorAll<HTMLElement>('main :is(a, button)')]
      .find((element) => element.textContent.replace(/\s+/g, ' ').trim() === label)!
      .click();
    await settle();
  }

  describe('on the page of a product', () => {
    it('show the average and what customers wrote', async () => {
      await open('/products/shirt', false);

      expect(page.querySelector('.title meter')?.getAttribute('aria-valuetext')).toBe(
        '4.5 out of 5 stars, Reviews: 2',
      );
      // Starts with what is to be seen, for people who say the name of a button to press it.
      expect(page.querySelector('.title .rating')?.getAttribute('aria-label')).toBe(
        '4.5 (2), 4.5 out of 5 stars',
      );
      expect(textOf('app-product-reviews li')).toContain('Mona');
      expect(textOf('app-product-reviews li')).toContain('Comment 2');
      expect(calls).not.toContain(MINE);
      expect(page.querySelector('app-own-review a')?.getAttribute('href')).toBe(
        '/login?returnUrl=%2Fproducts%2Fshirt%23reviews',
      );
    });

    it('load more, each one once', async () => {
      answers[PUBLIC] = list([review('3'), review('2')], 2);
      answers['GET products/5/reviews?page=2&pageSize=10'] = list([review('2'), review('1')], 2);
      await open('/products/shirt', false);
      await press('Show more reviews');

      expect(page.querySelectorAll('app-product-reviews li')).toHaveLength(3);
      expect(textOf('app-product-reviews')).not.toContain('Show more reviews');
    });

    it('open from the stars below the name', async () => {
      await open('/products/shirt', false);
      expect(page.querySelector('app-product-reviews')!.closest('[hidden]')).not.toBeNull();
      page.querySelector<HTMLElement>('.title .rating')!.click();
      await settle();

      expect(page.querySelector('app-product-reviews')!.closest('[hidden]')).toBeNull();
      expect(document.activeElement?.textContent).toBe('Reviews');
    });

    it('are where the links of other pages lead', async () => {
      await open('/products/shirt#reviews');
      expect(document.activeElement?.textContent).toBe('Reviews');
    });

    it('need stars', async () => {
      await open('/products/shirt');
      await press('Write a review');
      expect(document.activeElement).toBe(field('rating'));
      expect(field('rating').getAttribute('aria-valuetext')).toBe('Nothing chosen');
      await submit('app-own-review form.box');
      expect(textOf('#rating-error')).toBe('Choose from one to five stars.');
      expect(changes()).toEqual([]);

      fill('rating', '4');
      fill('comment', ' Soft ');
      answers['POST products/5/reviews'] = pending;
      await submit('app-own-review form.box');
      expect(changes()).toEqual(['POST products/5/reviews {"rating":4,"comment":"Soft"}']);
      expect(shownToasts()[0]).toContain('after the store has read it');
      expect(textOf('app-own-review article')).toContain('Waiting for approval');
    });

    it('can be changed and deleted by who wrote them', async () => {
      answers[MINE] = {
        canReview: true,
        review: { ...pending.review, status: 'Rejected', answer: 'Names a person' },
      };
      await open('/products/shirt');
      expect(textOf('app-own-review article')).toContain('Names a person');

      await press('Edit');
      expect(field('rating').value).toBe('4');
      fill('rating', '5');
      answers['PUT products/5/reviews/mine'] = pending;
      await submit('app-own-review form.box');
      expect(changes()).toEqual(['PUT products/5/reviews/mine {"rating":5,"comment":"Soft"}']);

      answers[MINE] = { canReview: true, review: null };
      await press('Delete');
      await answerQuestion(true);
      await settle();
      expect(changes().at(-1)).toBe('DELETE products/5/reviews/mine');
      expect(textOf('app-own-review')).toContain('Write a review');
    });

    it('can not be written without the product', async () => {
      answers[MINE] = { canReview: false, review: null };
      await open('/products/shirt');
      expect(textOf('app-own-review')).toContain('Only customers who received this product');
      expect(textOf('app-own-review')).not.toContain('Write a review');
    });
  });

  describe('of the store', () => {
    const WAITING = 'GET admin/reviews?status=Pending&page=1';
    const ALL = 'GET admin/reviews?page=1';
    const COUNTS = 'GET admin/reviews/counts';
    const other: AdminReview = {
      ...written,
      id: '8',
      customerName: 'Mona Adel',
      version: 'w1',
      orderId: null,
    };
    const tabs = () =>
      [...page.querySelectorAll('app-status-tabs a')].map((tab) =>
        tab.textContent.replace(/\s+/g, ' ').trim(),
      );
    const boxes = () => [
      ...page.querySelectorAll<HTMLInputElement>('.review input[type="checkbox"]'),
    ];
    const everybody = () => page.querySelector<HTMLInputElement>('.chosen input')!;
    const items = () => [...document.querySelectorAll<HTMLElement>('.p-menu-item a')];
    const names = () => items().map((item) => item.textContent.trim());

    async function click(element: HTMLElement): Promise<void> {
      element.click();
      await settle();
    }

    async function openMenu(row = 0): Promise<void> {
      await click(page.querySelectorAll<HTMLElement>('app-row-menu button')[row]);
    }

    function signInWith(...permissions: Permission[]): void {
      answers['POST auth/login'] = loginAs({
        ...productManager,
        permissions: ['dashboard.read', 'reviews.manage', ...permissions],
      });
    }

    beforeEach(() => {
      signInWith('orders.read');
      answers[WAITING] = list([written, other]);
      answers[COUNTS] = { pending: 2, approved: 30, rejected: 4 };
      answers['GET admin/reviews/counts?rating=5'] = { pending: 0, approved: 0, rejected: 0 };
    });

    it('start with those that wait', async () => {
      await open('/admin/reviews');

      expect(textOf('.review')).toContain('Sara Ali');
      expect(tabs()).toEqual(['To review 2', 'Published 30', 'Rejected 4', 'All 36']);
      expect(textOf('app-status-tabs [aria-current]')).toContain('To review');
    });

    it('are found by their stars in every tab', async () => {
      answers['GET admin/reviews?status=Approved&page=1'] = list([]);
      answers['GET admin/reviews?rating=5&status=Approved&page=1'] = list([]);
      await open('/admin/reviews?status=Approved');
      expect(textOf('app-admin-reviews')).toContain('There are no reviews here.');

      fill('rating', '5');
      await settle();
      expect(url()).toBe('/admin/reviews?status=Approved&rating=5');
      expect(textOf('app-admin-reviews')).toContain('No reviews match these filters.');
    });

    it('are published from the row', async () => {
      await open('/admin/reviews');
      answers['POST admin/reviews/9/approve'] = written;
      answers[WAITING] = list([other]);
      await press('Publish');

      expect(changes()).toEqual(['POST admin/reviews/9/approve {"version":"v1"}']);
      expect(shownToasts()).toEqual(['The review of Sara Ali is in the store']);
      expect(page.querySelectorAll('.review')).toHaveLength(1);
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('are hidden again with a reason', async () => {
      answers[ALL] = list([{ ...written, status: 'Approved' }]);
      await open('/admin/reviews?status=All');
      await openMenu();
      expect(names()).toEqual([
        'View the product in the store',
        "The customer's order",
        'Hide from the store',
      ]);
      await click(items()[2]);
      fill('answer', 'Names a person');
      answers['POST admin/reviews/9/reject'] = written;
      answers[ALL] = list([{ ...written, status: 'Rejected', answer: 'Names a person' }]);
      await submit('app-reject-review-dialog form');

      expect(changes()).toEqual([
        'POST admin/reviews/9/reject {"answer":"Names a person","version":"v1"}',
      ]);
      expect(textOf('app-review-status')).toBe('Not shown');
      // The row is still there.
      expect(document.activeElement?.id).toBe('review-9');
    });

    it('have to be read again after a change', async () => {
      await open('/admin/reviews');
      answers['POST admin/reviews/9/approve'] = new ApiError(409, 'review_changed');
      answers[WAITING] = list([{ ...written, comment: 'Other words', version: 'v2' }]);
      await press('Publish');

      expect(shownToasts()[0]).toContain('Read it again before you decide.');
      expect(textOf('.review')).toContain('Other words');
    });

    it('are published together', async () => {
      await open('/admin/reviews');
      expect(textOf('.chosen')).toBe('Choose all reviews on this page');
      await click(boxes()[0]);
      expect(textOf('.chosen')).toBe('Chosen: 1Publish chosen Reject chosen');
      expect(everybody().checked).toBe(false);
      await click(everybody());
      expect(boxes().map((box) => box.checked)).toEqual([true, true]);

      answers['POST admin/reviews/approve'] = { changed: 1, skipped: 1 };
      answers[WAITING] = list([{ ...other, comment: 'Other words', version: 'w2' }]);
      await press('Publish chosen');
      expect(changes()).toEqual([
        'POST admin/reviews/approve {"reviews":[{"id":"9","version":"v1"},{"id":"8","version":"w1"}]}',
      ]);
      expect(shownToasts()[0]).toBe('Reviews published: 1');
      expect(shownToasts()[1]).toContain('Reviews that stayed as they were: 1.');
      // It has other words now, so it has to be chosen again.
      expect(boxes().map((box) => box.checked)).toEqual([false]);
    });

    it('are rejected together for one reason', async () => {
      answers[ALL] = list([
        written,
        other,
        { ...written, id: '7', version: 'x1', status: 'Rejected' },
      ]);
      await open('/admin/reviews?status=All');
      await click(everybody());
      await press('Reject chosen');
      expect(textOf('app-reject-review-dialog')).toContain('the chosen reviews (2)');

      fill('answer', ' Not about the product ');
      answers['POST admin/reviews/reject'] = { changed: 2, skipped: 0 };
      await submit('app-reject-review-dialog form');
      expect(changes()).toEqual([
        'POST admin/reviews/reject {"answer":"Not about the product","reviews":[{"id":"9","version":"v1"},{"id":"8","version":"w1"}]}',
      ]);
      expect(shownToasts()).toEqual(['Reviews rejected: 2']);
    });

    it('lead to the first page when the last one is empty', async () => {
      answers['GET admin/reviews?status=Pending&page=2'] = list([]);
      await open('/admin/reviews?page=2');
      await settle();

      expect(url()).toBe('/admin/reviews');
    });

    it('only lead to orders that the employee may see', async () => {
      signInWith();
      await open('/admin/reviews');
      await openMenu();

      expect(names()).toEqual(['View the product in the store', 'Reject the review']);
    });
  });
});
