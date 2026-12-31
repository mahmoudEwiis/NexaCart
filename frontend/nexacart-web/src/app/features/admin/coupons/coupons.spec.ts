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
import { loginAs, productManager } from '../../../testing/users';

/** The first moment of a day here, wherever the tests run. */
const midnight = (month: number, day: number) => new Date(2027, month - 1, day).toISOString();
const noon = new Date(2027, 0, 1, 12).toISOString();

const terms = {
  id: 4,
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
  id: 5,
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
const shirt = { id: 1, name: 'Shirt', nameAr: 'قميص', slug: 'shirt' };
const men = { id: 9, name: 'Men', nameAr: null, slug: 'men' };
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
      'GET admin/coupons/4': summer,
      'GET admin/categories': [{ ...men, parentId: null, isActive: true }],
      'GET admin/products?search=mug&page=1': pageOf({ id: 2, name: 'Mug', nameAr: null }),
      'POST admin/coupons': summer,
      'PUT admin/coupons/4': summer,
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
            get: (path: Path, query: ApiQuery = {}) => {
              const known = Object.entries(query).filter(([, value]) => value !== undefined);
              const text = new URLSearchParams(known as [string, string][]).toString();
              return answer(`GET ${path.join('/')}${text && `?${text}`}`);
            },
            post: send('POST'),
            put: send('PUT'),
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
  const field = (name: string) =>
    main().querySelector<HTMLInputElement>(`:is(input, select)[name="${name}"]`)!;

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

  it('lists what the coupons do', async () => {
    await open('/admin/coupons');
    const [first, second] = [...main().querySelectorAll('.list > li')].map(clean);

    expect(first).toContain(
      '10% off · up to EGP 50.50 · for EGP 200 or more · some products onlyFrom 1 Jan 2027 · Until 31 Jan 2027',
    );
    expect(first).toContain('Active Orders: 3 of 100');
    expect(second).toBe('FREEFree deliveryExpired Orders: 3');
    expect(main().querySelector('.list a')?.getAttribute('href')).toBe('/admin/coupons/4');
  });

  it('keeps the filter in the address', async () => {
    answers['GET admin/coupons?search=sum&state=Expired&page=1'] = pageOf();
    await open('/admin/coupons?state=Nonsense');
    await fill({ search: ' sum ', state: 'Expired' });
    await press('Search');

    expect(url()).toBe('/admin/coupons?search=sum&state=Expired');
    expect(main().textContent).toContain('No coupons match.');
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
          productIds: [2],
          categoryIds: [9],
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
      categoryIds: [9],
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
    await vi.waitFor(() => expect(main().querySelector('dialog[open]')).not.toBeNull());
    main().querySelector('dialog')!.close('');
    await leaving;
    expect(url()).toBe('/admin/coupons/new');
  });

  it('keeps the products for employees who can not see them', async () => {
    await open('/admin/coupons/4', ['dashboard.read', 'coupons.manage']);
    expect(calls).not.toContain('GET admin/categories');
    expect(field('productIds')).toBeNull();
    expect(text('form ul')).toBe('ShirtMen');
    await press('Save');

    expect(sent[0].body).toMatchObject({ productIds: [1], categoryIds: [9] });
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
    expect(text('.list li .end')).toBe('Total EGP 240 Discount EGP 20');
    // Opening an order needs another permission.
    expect(main().querySelector('.list a')).toBeNull();
  });

  it('is only for employees who manage coupons', async () => {
    await open('/admin/coupons', ['dashboard.read', 'products.read']);
    expect(url()).not.toBe('/admin/coupons');
    expect(calls).not.toContain('GET admin/coupons?page=1');
  });
});
