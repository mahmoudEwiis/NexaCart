import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiQuery, ApiService } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { Coupon, CouponDetails, CouponSummary } from '../../../core/coupons/coupon.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastAction, ToastService } from '../../../core/toast/toast.service';
import { loginAs, productManager } from '../../../testing/users';
import { answerQuestion, controlOf } from '../../../testing/controls';

/** The first moment of a day here, wherever the tests run. */
const midnight = (month: number, day: number) => new Date(2027, month - 1, day).toISOString();
const noon = new Date(2027, 0, 1, 12).toISOString();

const terms = {
  id: '4',
  code: 'SUMMER',
  state: 'Active',
  discountType: 'Percentage',
  discountValue: 10,
  minimumOrderAmount: 200,
  maximumDiscountAmount: 50.5,
  startsAt: noon,
  endsAt: midnight(2, 1),
  totalUsageLimit: 100,
  perCustomerUsageLimit: 1,
  usedCount: 3,
} as const;
const row: CouponSummary = { ...terms, isRestricted: true };
const free: CouponSummary = {
  ...terms,
  id: '5',
  code: 'FREE',
  state: 'Expired',
  discountType: 'FreeShipping',
  discountValue: null,
  minimumOrderAmount: null,
  maximumDiscountAmount: null,
  startsAt: null,
  endsAt: null,
  totalUsageLimit: null,
  perCustomerUsageLimit: null,
  isRestricted: false,
};
const counts = { Active: 12, Inactive: 1, Scheduled: 0, Expired: 2, UsedUp: 0 };
const shirt = { id: '1', name: 'Shirt', nameAr: 'قميص', slug: 'shirt' };
const men = { id: '9', name: 'Men', nameAr: null, slug: 'men' };
const summer: Coupon = { ...terms, isActive: true, products: [shirt], categories: [men] };
const pageOf = (...items: unknown[]) => ({
  items,
  page: 1,
  totalCount: items.length,
  totalPages: 1,
});

describe('coupons of the store', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  /** By method, path and query. An error is thrown. */
  let answers: Record<string, unknown>;
  let sent: { readonly call: string; readonly body: CouponDetails }[];
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    sent = [];
    answers = {
      'GET cart': { items: [], itemCount: 0, subtotal: 0, canCheckout: false, coupon: null },
      'GET admin/coupons?page=1': pageOf(row, free),
      'GET admin/coupons/counts': counts,
      'GET admin/coupons/4': summer,
      'GET admin/categories': [{ ...men, parentId: null, isActive: true }],
      'GET admin/products?search=mug&page=1': pageOf({ id: '2', name: 'Mug', nameAr: null }),
      'POST admin/coupons': summer,
      'PUT admin/coupons/4': summer,
      'PATCH admin/coupons/4/status': { ...summer, state: 'Inactive' },
      'DELETE admin/coupons/6': null,
    };
    const answer = (call: string) => {
      calls.push(call);
      const result = answers[call];
      return result instanceof Error ? throwError(() => result) : of(result);
    };
    type Path = readonly (string | number)[];
    const send = (method: string) => (path: Path, body: CouponDetails) => {
      const call = `${method} ${path.join('/')}`;
      if (path[0] === 'admin') {
        sent.push({ call, body });
      }
      return answer(call);
    };

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get: (path: Path, query: ApiQuery = {}) => {
              const known = Object.entries(query).filter(([, value]) => value !== undefined);
              const text = new URLSearchParams(known as [string, string][]).toString();
              return answer(`GET ${path.join('/')}${text && `?${text}`}`);
            },
            post: send('POST'),
            put: send('PUT'),
            patch: send('PATCH'),
            delete: send('DELETE'),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(
    url: string,
    permissions: Permission[] = ['dashboard.read', 'coupons.manage', 'products.read'],
  ): Promise<void> {
    answers['POST auth/login'] = loginAs({ ...productManager, permissions });
    answers['POST cart/merge'] = { cart: answers['GET cart'], changes: [] };
    await TestBed.inject(SessionService).login({ email: 'a@example.com', password: 'Passw0rd1' });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const main = () => page.querySelector('app-admin-layout main')!;
  const clean = (element?: Element | null) => element?.textContent.replace(/\s+/g, ' ').trim();
  const text = (selector: string) => clean(main().querySelector(selector));
  const url = () => TestBed.inject(Router).url;
  const field = (name: string) => controlOf<HTMLInputElement>(main(), name)!;

  async function fill(values: Record<string, string>): Promise<void> {
    for (const [name, value] of Object.entries(values)) {
      field(name).value = value;
      field(name).dispatchEvent(new Event(field(name).tagName === 'SELECT' ? 'change' : 'input'));
      await settle();
    }
  }

  async function press(label: string): Promise<void> {
    [...main().querySelectorAll<HTMLElement>(':is(a, button)')]
      .find((element) => clean(element) === label)!
      .click();
    await settle();
  }

  const tabs = () => [...main().querySelectorAll('app-status-tabs a')].map(clean);
  const menuItems = () => [...document.querySelectorAll<HTMLElement>('.p-menu-item-link')];
  /** Presses the button at the end of a row, which opens its menu or closes it. */
  async function openMenu(index: number): Promise<void> {
    main().querySelectorAll<HTMLElement>('app-row-menu button')[index].click();
    await settle();
  }

  it('lists what the coupons do', async () => {
    await open('/admin/coupons');
    const [first, second] = [...main().querySelectorAll('.row')].map(clean);

    expect(first).toContain(
      '10% offup to EGP 50.50 · for EGP 200 or more · 1 per customer · some products only3 of 100',
    );
    expect(first).toContain('From 1 Jan 2027 Until 31 Jan 2027Active');
    expect(second).toBe('FREEFree delivery3No limit Always Expired');
    expect(main().querySelector('.row a')?.getAttribute('href')).toBe('/admin/coupons/4');
  });

  it('keeps the filter in the address', async () => {
    answers['GET admin/coupons?state=Expired&page=2'] = pageOf(free);
    answers['GET admin/coupons?search=sum&state=Expired&page=1'] = pageOf();
    answers['GET admin/coupons?search=sum&page=1'] = pageOf(row);
    answers['GET admin/coupons/counts?search=sum'] = {
      ...counts,
      Active: 1,
      Inactive: 0,
      Expired: 0,
    };
    await open('/admin/coupons?state=Expired&page=2');
    await fill({ search: ' sum ' });
    await press('Search');

    expect(url()).toBe('/admin/coupons?state=Expired&search=sum');
    expect(main().textContent).toContain('No coupons match.');
    expect(tabs()).toEqual([
      'All 1',
      'Active 1',
      'Turned off 0',
      'Starts later 0',
      'Expired 0',
      'Used up 0',
    ]);
    expect(text('app-status-tabs [aria-current]')).toBe('Expired 0');

    await press('All 1');
    expect(url()).toBe('/admin/coupons?search=sum');
  });

  it('shows every coupon for a state that does not exist, and tabs without their numbers', async () => {
    answers['GET admin/coupons/counts'] = new ApiError(500, 'unexpected_error');
    await open('/admin/coupons?state=Nonsense');

    expect(main().querySelectorAll('.row')).toHaveLength(2);
    expect(text('app-status-tabs [aria-current]')).toBe('All');
  });

  it('turns a coupon off, and back on from the message', async () => {
    const success = vi.spyOn(TestBed.inject(ToastService), 'success');
    await open('/admin/coupons');
    const quick = main().querySelector<HTMLButtonElement>('.row button[title="Turn off"]')!;
    quick.click();
    await settle();

    expect(sent).toEqual([{ call: 'PATCH admin/coupons/4/status', body: { isActive: false } }]);
    expect(clean(main().querySelector('.row'))).toContain('Turned off');
    expect(quick.title).toBe('Turn on');
    expect(calls.filter((call) => call === 'GET admin/coupons/counts')).toHaveLength(2);
    // One that is over can't be turned on.
    expect(main().querySelectorAll('.row')[1].querySelector('button[title^="Turn"]')).toBeNull();

    answers['PATCH admin/coupons/4/status'] = summer;
    const [message, params, undo] = success.mock.lastCall!;
    expect([message, params]).toEqual(['coupon.paused', { code: 'SUMMER' }]);
    (undo as ToastAction).run();
    await settle();
    expect(sent[1].body).toEqual({ isActive: true });
    expect(quick.title).toBe('Turn off');
    expect(document.activeElement).toBe(quick);
  });

  it('only offers to delete coupons that no order has', async () => {
    const unused = { ...free, id: '6', code: 'UNUSED', usedCount: 0 };
    answers['GET admin/coupons?page=1'] = pageOf(row, unused);
    await open('/admin/coupons');
    expect(clean(main().querySelectorAll('.row')[1])).toContain('Not used yet');

    await openMenu(0);
    expect(menuItems().map(clean)).toEqual(['Orders with the coupon', 'Make a copy']);
    await openMenu(0);
    await openMenu(1);
    expect(menuItems().map(clean)).toEqual(['Orders with the coupon', 'Make a copy', 'Delete']);

    answers['GET admin/coupons?page=1'] = pageOf(row);
    menuItems()[2].click();
    await answerQuestion(true);
    await settle();
    expect(sent.map(({ call }) => call)).toEqual(['DELETE admin/coupons/6']);
    expect(main().querySelectorAll('.row')).toHaveLength(1);
    expect(document.activeElement).toBe(main().querySelector('h1'));
  });

  it('copies a code, or says that the browser refused', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const toast = TestBed.inject(ToastService);
    const [success, error] = [vi.spyOn(toast, 'success'), vi.spyOn(toast, 'error')];
    await open('/admin/coupons');
    const copy = main().querySelector<HTMLButtonElement>('app-copy-button button')!;
    expect(copy.getAttribute('aria-label')).toBe('Copy SUMMER');
    copy.click();
    await settle();
    expect(writeText).toHaveBeenCalledWith('SUMMER');
    expect(success).toHaveBeenLastCalledWith('form.copied', { text: 'SUMMER' });

    writeText.mockRejectedValue(new Error('denied'));
    copy.click();
    await settle();
    expect(error).toHaveBeenCalledWith('form.copyFailed');
  });

  it('starts a new coupon as a copy', async () => {
    answers['GET admin/coupons/4'] = { ...summer, state: 'Expired', isActive: false };
    await open('/admin/coupons/new?from=4');
    expect(main().textContent).toContain('A copy of SUMMER. Give it a code of its own.');
    expect(field('code').value).toBe('');
    // Those of an old coupon would end the new one right away.
    expect(field('endsAt').value).toBe('');
    await fill({ code: 'SUMMER-2' });
    await press('Save');

    expect(sent[0].call).toBe('POST admin/coupons');
    expect(sent[0].body).toMatchObject({
      code: 'SUMMER-2',
      discountValue: 10,
      maximumDiscountAmount: 50.5,
      startsAt: null,
      endsAt: null,
      totalUsageLimit: 100,
      productIds: ['1'],
      categoryIds: ['9'],
      isActive: true,
    });
  });

  it('adds a coupon for chosen products', async () => {
    await open('/admin/coupons/new');
    await fill({
      code: ' new-1 ',
      discountValue: '12.5',
      startsAt: '2027-03-01',
      endsAt: '2027-03-31',
      totalUsageLimit: '10',
    });
    await fill({ productIds: 'mug' });
    const enter = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });
    field('productIds').dispatchEvent(enter);
    await settle();
    expect(enter.defaultPrevented).toBe(true);
    main().querySelector<HTMLInputElement>('.found input')!.click();
    field('categoryIds').click();
    await settle();
    expect(text('.chosen li')).toBe('Mug Remove');
    await press('Save');

    expect(sent).toEqual([
      {
        call: 'POST admin/coupons',
        body: {
          code: 'new-1',
          discountType: 'Percentage',
          discountValue: 12.5,
          maximumDiscountAmount: null,
          minimumOrderAmount: null,
          startsAt: midnight(3, 1),
          // The whole last day counts.
          endsAt: midnight(4, 1),
          totalUsageLimit: 10,
          perCustomerUsageLimit: null,
          productIds: ['2'],
          categoryIds: ['9'],
          isActive: true,
        },
      },
    ]);
    expect(url()).toBe('/admin/coupons');
  });

  it('checks the fields against each other', async () => {
    await open('/admin/coupons/new');
    await fill({
      code: 'a b',
      discountValue: '101',
      startsAt: '2027-03-02',
      endsAt: '2027-03-01',
      totalUsageLimit: '5',
      perCustomerUsageLimit: '6',
    });
    await press('Save');

    expect(sent).toEqual([]);
    expect(document.activeElement).toBe(field('code'));
    const errors = ['code', 'discountValue', 'endsAt', 'perCustomerUsageLimit'];
    expect([...main().querySelectorAll('.error')].map(({ id }) => id)).toEqual(
      errors.map((name) => `${name}-error`),
    );

    await fill({
      code: 'ok-1',
      discountType: 'FixedAmount',
      startsAt: '2027-03-01',
      totalUsageLimit: '',
    });
    expect(main().querySelector('.error')).toBeNull();
    expect(field('maximumDiscountAmount')).toBeNull();
    await press('Save');
    expect(sent[0].body).toMatchObject({ discountType: 'FixedAmount', discountValue: 101 });
  });

  it('changes a coupon without moving its start', async () => {
    await open('/admin/coupons/4');
    expect(field('startsAt').value).toBe('2027-01-01');
    expect(field('endsAt').value).toBe('2027-01-31');
    expect(field('maximumDiscountAmount').value).toBe('50.5');
    await fill({ discountType: 'FreeShipping' });
    expect(field('discountValue')).toBeNull();
    await press('Remove');
    field('isActive').click();
    await press('Save');

    expect(sent[0].call).toBe('PUT admin/coupons/4');
    expect(sent[0].body).toMatchObject({
      discountType: 'FreeShipping',
      discountValue: null,
      maximumDiscountAmount: null,
      startsAt: noon,
      endsAt: midnight(2, 1),
      productIds: [],
      categoryIds: ['9'],
      isActive: false,
    });
  });

  it('explains a code that is taken, and asks before leaving', async () => {
    answers['POST admin/coupons'] = new ApiError(409, 'coupon_code_taken');
    await open('/admin/coupons/new');
    await fill({ code: 'SUMMER', discountValue: '5' });
    await press('Save');
    expect(text('#code-error')).toBe('Another coupon has this code.');
    expect(document.activeElement).toBe(field('code'));

    // The page isn't stable while it waits for an answer about leaving.
    const leaving = harness.navigateByUrl('/admin/coupons');
    await answerQuestion(false);
    await leaving;
    expect(url()).toBe('/admin/coupons/new');
  });

  it('keeps the products for employees who can not see them', async () => {
    await open('/admin/coupons/4', ['dashboard.read', 'coupons.manage']);
    expect(calls).not.toContain('GET admin/categories');
    expect(field('productIds')).toBeNull();
    expect(text('form ul')).toBe('ShirtMen');
    await press('Save');

    expect(sent[0].body).toMatchObject({ productIds: ['1'], categoryIds: ['9'] });
  });

  it('shows the orders with a coupon', async () => {
    answers['GET admin/coupons/4/usages?page=1'] = pageOf({
      orderId: 31,
      orderNumber: '270101-048213',
      customerName: 'Sara Ali',
      discountAmount: 20,
      grandTotal: 240,
      usedAt: noon,
    });
    await open('/admin/coupons/4/usages');
    expect(text('h1')).toBe('Orders with the coupon SUMMER');
    expect(text('.row')).toContain('Sara AliEGP 20EGP 240');
    // Opening an order needs another permission.
    expect(main().querySelector('.row a')).toBeNull();
  });

  it('is only for employees who manage coupons', async () => {
    await open('/admin/coupons', ['dashboard.read', 'products.read']);
    expect(url()).not.toBe('/admin/coupons');
    expect(calls).not.toContain('GET admin/coupons?page=1');
  });
});
