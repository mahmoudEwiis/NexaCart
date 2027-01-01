import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { Customer, CustomerSummary } from '../../../core/customers/customer.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { AdminOrderSummary } from '../../../core/orders/admin-order.models';
import { loginAs, productManager } from '../../../testing/users';
import { controlOf, shownToasts } from '../../../testing/controls';

const sara: CustomerSummary = {
  id: '7',
  fullName: 'Sara Ali',
  email: 'sara@example.com',
  phoneNumber: '+201012345678',
  isActive: true,
  isEmployee: false,
  orderCount: 3,
  paidTotal: 260,
  lastOrderAt: '2026-11-12T10:00:00Z',
  createdAt: '2027-01-01T10:00:00Z',
};

/** Registered, but never ordered. */
const mona: CustomerSummary = {
  ...sara,
  id: '6',
  fullName: 'Mona Adel',
  email: 'mona@example.com',
  phoneNumber: null,
  isActive: false,
  orderCount: 0,
  paidTotal: 0,
  lastOrderAt: null,
};

const active: Customer = {
  customer: sara,
  emailConfirmed: true,
  language: 'ar',
  cancelledCount: 1,
  returnedCount: 0,
  deactivation: null,
};

const inactive: Customer = {
  ...active,
  customer: { ...sara, isActive: false },
  deactivation: {
    reason: 'Refuses every order',
    userName: 'Omar Adel',
    createdAt: '2027-01-02T10:00:00Z',
  },
};

const order: AdminOrderSummary = {
  id: '31',
  number: '270101-048213',
  status: 'Processing',
  paymentMethod: 'CashOnDelivery',
  isPaid: false,
  customerName: 'Sara Ali',
  customerId: '7',
  phoneNumber: '+201012345678',
  shipment: null,
  nextStatuses: ['Shipped', 'Cancelled'],
  canCollectPayment: false,
  version: 'v3',
  governorateName: 'Cairo',
  governorateNameAr: 'القاهرة',
  itemCount: 2,
  grandTotal: 260,
  createdAt: '2027-01-01T10:00:00Z',
};

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('customers of the store', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let details: Customer;
  let list: readonly CustomerSummary[];
  let permissions: readonly Permission[];
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const patch = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    permissions = ['dashboard.read', 'customers.read', 'customers.manage', 'orders.read'];
    details = active;
    list = [sara, mona];
    get.mockReset().mockImplementation((path) => {
      if (path[2] === 'counts') {
        return of({ active: 12, inactive: 3 });
      }
      if (path.length === 3) {
        return of(details);
      }
      const items = path[1] === 'orders' ? [order] : list;
      return of({ items, page: 1, totalPages: 1, totalCount: items.length });
    });
    post.mockReset().mockImplementation(() => of(loginAs({ ...productManager, permissions })));
    patch.mockReset().mockReturnValue(of(inactive));

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, patch } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    await TestBed.inject(SessionService).login({
      email: productManager.email,
      password: 'Passw0rd1',
    });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const textOf = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim() ?? null;
  const field = (name: string) => controlOf<HTMLInputElement>(page, name);
  const isOpen = () => page.querySelector('.p-dialog') !== null;
  const buttons = () =>
    [...page.querySelectorAll('app-customer-details > .header button')].map(textOf);

  function fill(name: string, value: string): void {
    const element = field(name)!;
    element.value = value;
    element.dispatchEvent(new Event(element.tagName === 'SELECT' ? 'change' : 'input'));
  }

  async function submit(form: string): Promise<void> {
    page.querySelector(form)!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  }

  async function press(label: string): Promise<void> {
    [...page.querySelectorAll<HTMLElement>('main :is(a, button)')]
      .find((element) => textOf(element) === label)!
      .click();
    await settle();
  }

  describe('list', () => {
    const cellsOf = (row: number) =>
      [...page.querySelectorAll('.row')[row].querySelectorAll('th, td')].map(textOf);
    const choices = () => [...document.querySelectorAll('.p-menu-item')].map(textOf);

    async function choose(row: number, label: string): Promise<void> {
      page.querySelectorAll<HTMLElement>('app-row-menu button')[row].click();
      await settle();
      [...document.querySelectorAll<HTMLElement>('.p-menu-item a')]
        .find((element) => textOf(element) === label)!
        .click();
      await settle();
    }

    it('shows what everybody paid and when they ordered last', async () => {
      await open('/admin/customers');

      expect(cellsOf(0).slice(0, 6)).toEqual([
        'SSara Alisara@example.com',
        '01012345678',
        '3',
        'EGP 260',
        '12 Nov 2026',
        'Active',
      ]);
      expect(cellsOf(1).slice(1, 6)).toEqual(['None', '0', 'EGP 0', 'None', 'Deactivated']);
      expect(page.querySelector('.row a')?.getAttribute('href')).toBe('/admin/customers/7');
      expect([...page.querySelectorAll('app-status-tabs a')].map(textOf)).toEqual([
        'All 15',
        'Active 12',
        'Deactivated 3',
      ]);
    });

    it('says today and yesterday', async () => {
      const yesterday = new Date();
      yesterday.setDate(yesterday.getDate() - 1);
      list = [
        { ...sara, lastOrderAt: new Date().toISOString() },
        { ...mona, lastOrderAt: yesterday.toISOString() },
      ];
      await open('/admin/customers');

      expect([cellsOf(0)[4], cellsOf(1)[4]]).toEqual(['Today', 'Yesterday']);
    });

    it('is found by what is in the address', async () => {
      await open('/admin/customers?search=sara&status=inactive&sort=paid&page=2');

      expect(get).toHaveBeenCalledWith(['admin', 'customers'], {
        search: 'sara',
        isActive: false,
        sort: 'HighestPaid',
        page: 2,
      });
      expect(get).toHaveBeenCalledWith(['admin', 'customers', 'counts'], { search: 'sara' });
      expect(field('search')?.value).toBe('sara');
      expect(field('sort')?.value).toBe('paid');
      expect(textOf(page.querySelector('app-status-tabs [aria-current]'))).toContain('Deactivated');
    });

    it('searches and sorts from the first page, in the same tab', async () => {
      await open('/admin/customers?status=active&page=3');
      fill('search', ' mona ');
      await submit('search form');
      expect(TestBed.inject(Router).url).toBe('/admin/customers?status=active&search=mona');

      fill('sort', 'order');
      await settle();
      expect(TestBed.inject(Router).url).toBe(
        '/admin/customers?status=active&search=mona&sort=order',
      );
    });

    it('says when nobody matches', async () => {
      list = [];
      await open('/admin/customers?search=nobody&status=nonsense&sort=nonsense');

      expect(textOf(page.querySelector('main'))).toContain('No customers match these filters.');
      expect(get).toHaveBeenCalledWith(['admin', 'customers'], {
        search: 'nobody',
        isActive: undefined,
        sort: 'Newest',
        page: 1,
      });
    });

    it('leads to the orders, copies the number and writes an email', async () => {
      await open('/admin/customers');

      const [first, second] = page.querySelectorAll('.row');
      expect(first.querySelector('.actions a')?.getAttribute('href')).toBe(
        '/admin/orders?search=sara@example.com',
      );
      expect(first.querySelector('app-copy-button button')?.getAttribute('aria-label')).toBe(
        'Copy 01012345678',
      );
      // Without orders and a number.
      expect(second.querySelector('.actions a')).toBeNull();
      expect(second.querySelector('app-copy-button')).toBeNull();

      page.querySelector<HTMLElement>('app-row-menu button')!.click();
      await settle();
      expect(document.querySelector('.p-menu a[href="mailto:sara@example.com"]')).not.toBeNull();
    });

    it('deactivates an account with a reason', async () => {
      await open('/admin/customers');
      await choose(0, 'Deactivate the account');
      expect(isOpen()).toBe(true);
      fill('reason', 'Refuses every order');
      await submit('app-deactivate-dialog form');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', '7', 'status'], {
        isActive: false,
        reason: 'Refuses every order',
      });
      expect(cellsOf(0)[5]).toBe('Deactivated');
      expect(shownToasts()).toEqual(['The account of Sara Ali is deactivated']);
      expect(get.mock.calls.filter(([path]) => path[2] === 'counts')).toHaveLength(2);
    });

    it('activates an account at once', async () => {
      patch.mockReturnValue(of({ ...active, customer: { ...mona, isActive: true } }));
      await open('/admin/customers');
      await choose(1, 'Activate the account');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', '6', 'status'], { isActive: true });
      expect(cellsOf(1)[5]).toBe('Active');
      expect(shownToasts()).toEqual(['The account of Mona Adel is active again']);
    });

    it('loads the list again when the server refuses', async () => {
      patch.mockReturnValue(throwError(() => new ApiError(404, 'customer_not_found')));
      await open('/admin/customers');
      get.mockClear();
      await choose(1, 'Activate the account');

      expect(shownToasts()).toHaveLength(1);
      expect(get.mock.calls.map(([path]) => path.length)).toEqual([2, 3]);
    });

    it('never offers to deactivate an employee', async () => {
      list = [{ ...sara, isEmployee: true }];
      await open('/admin/customers');
      page.querySelector<HTMLElement>('app-row-menu button')!.click();
      await settle();

      expect(choices()).toEqual(['View the customer', 'Send an email']);
    });

    it('only offers what the employee may do', async () => {
      permissions = ['dashboard.read', 'customers.read'];
      await open('/admin/customers');
      page.querySelector<HTMLElement>('app-row-menu button')!.click();
      await settle();

      expect(choices()).toEqual(['View the customer', 'Send an email']);
      expect(page.querySelector('.actions a')).toBeNull();
    });
  });

  describe('page of a customer', () => {
    it('shows the account and its orders', async () => {
      await open('/admin/customers/7?page=2');

      const text = textOf(page.querySelector('main'))!;
      expect(text).toContain('Sara Ali');
      expect(text).toContain('Language of emailsArabic');
      expect(text).toContain('Cancelled orders1');
      expect(get).toHaveBeenCalledWith(['admin', 'orders'], { customerId: '7', page: 2 });
      expect(page.querySelector('.order a')?.getAttribute('href')).toBe('/admin/orders/31');
    });

    it('deactivates an account with a reason', async () => {
      await open('/admin/customers/7');
      await press('Deactivate the account');
      expect(isOpen()).toBe(true);

      await submit('app-deactivate-dialog form');
      expect(patch).not.toHaveBeenCalled();
      expect(textOf(page.querySelector('[id="reason-error"]'))).toBeTruthy();

      fill('reason', ' Refuses every order ');
      await submit('app-deactivate-dialog form');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', '7', 'status'], {
        isActive: false,
        reason: 'Refuses every order',
      });
      expect(isOpen()).toBe(false);
      expect(shownToasts()).toEqual(['Saved.']);
      expect(textOf(page.querySelector('.notice'))).toContain('Refuses every order');
      expect(buttons()).toEqual(['Activate the account']);
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('stays open when the server refuses', async () => {
      patch.mockReturnValue(throwError(() => new ApiError(422, 'customer_is_employee')));
      await open('/admin/customers/7');
      await press('Deactivate the account');
      fill('reason', 'Test');
      await submit('app-deactivate-dialog form');

      expect(isOpen()).toBe(true);
      expect(textOf(page.querySelector('app-deactivate-dialog [role="alert"]'))).toContain(
        'an employee',
      );
    });

    it('activates an account again', async () => {
      details = inactive;
      patch.mockReturnValue(of(active));
      await open('/admin/customers/7');
      await press('Activate the account');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', '7', 'status'], { isActive: true });
      expect(page.querySelector('.notice')).toBeNull();
      expect(buttons()).toEqual(['Deactivate the account']);
    });

    it('explains why the account of an employee has no button', async () => {
      details = { ...active, customer: { ...sara, isEmployee: true } };
      await open('/admin/customers/7');

      expect(buttons()).toEqual([]);
      expect(textOf(page.querySelector('main'))).toContain('This is the account of an employee');
    });

    it('only offers what the employee may do', async () => {
      permissions = ['dashboard.read', 'customers.read'];
      await open('/admin/customers/7');

      expect(buttons()).toEqual([]);
      expect(page.querySelector('app-order-table')).toBeNull();
      expect(get).not.toHaveBeenCalledWith(['admin', 'orders'], expect.anything());
    });
  });
});
