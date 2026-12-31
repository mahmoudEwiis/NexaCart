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

const sara: CustomerSummary = {
  id: 7,
  fullName: 'Sara Ali',
  email: 'sara@example.com',
  phoneNumber: '+201012345678',
  isActive: true,
  orderCount: 3,
  createdAt: '2027-01-01T10:00:00Z',
};

const active: Customer = {
  customer: sara,
  emailConfirmed: true,
  language: 'ar',
  isEmployee: false,
  cancelledCount: 1,
  returnedCount: 0,
  paidTotal: 260,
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
  id: 31,
  number: '270101-048213',
  status: 'Processing',
  paymentMethod: 'CashOnDelivery',
  isPaid: false,
  customerName: 'Sara Ali',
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
    list = [sara, { ...sara, id: 6, fullName: 'Mona Adel', phoneNumber: null, isActive: false }];
    get.mockReset().mockImplementation((path) => {
      if (path.length === 3) {
        return of(details);
      }
      const items = path[1] === 'orders' ? [order] : list;
      return of({ items, page: 1, totalPages: 1, totalCount: items.length });
    });
    post.mockReset().mockImplementation(() => of(loginAs({ ...productManager, permissions })));
    patch.mockReset().mockReturnValue(of(inactive));

    // The test browser has no modal dialogs.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
    HTMLDialogElement.prototype.close = function () {
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };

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
  const field = (name: string) =>
    page.querySelector<HTMLInputElement>(`:is(input, select, textarea)[name="${name}"]`);
  const isOpen = () => page.querySelector('dialog[open]') !== null;
  const buttons = () =>
    [...page.querySelectorAll('app-customer-details > .buttons button')].map(textOf);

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
    it('shows who can sign in and how often they ordered', async () => {
      await open('/admin/customers');

      const rows = [...page.querySelectorAll('.row')].map(textOf);
      expect(rows[0]).toContain('Sara Ali');
      expect(rows[0]).toContain('sara@example.com · 01012345678');
      expect(rows[0]).toContain('Active');
      expect(rows[0]).toContain('Orders: 3');
      expect(rows[1]).toContain('Deactivated');
      expect(page.querySelector('.row a')?.getAttribute('href')).toBe('/admin/customers/7');
    });

    it('is found by the filters in the address', async () => {
      await open('/admin/customers?search=sara&status=inactive&page=2');

      expect(get).toHaveBeenCalledWith(['admin', 'customers'], {
        search: 'sara',
        isActive: false,
        page: 2,
      });
      expect(field('search')?.value).toBe('sara');
      expect(field('status')?.value).toBe('inactive');
    });

    it('searches from the first page', async () => {
      await open('/admin/customers?page=3');
      fill('search', ' mona ');
      fill('status', 'active');
      await submit('search form');

      expect(TestBed.inject(Router).url).toBe('/admin/customers?search=mona&status=active');
    });

    it('says when nobody matches', async () => {
      list = [];
      await open('/admin/customers?search=nobody&status=nonsense');

      expect(textOf(page.querySelector('main'))).toContain('No customers match these filters.');
      expect(get).toHaveBeenCalledWith(['admin', 'customers'], {
        search: 'nobody',
        isActive: undefined,
        page: 1,
      });
    });
  });

  describe('page of a customer', () => {
    it('shows the account and its orders', async () => {
      await open('/admin/customers/7?page=2');

      const text = textOf(page.querySelector('main'))!;
      expect(text).toContain('Sara Ali');
      expect(text).toContain('Language of emailsArabic');
      expect(text).toContain('Cancelled orders1');
      expect(get).toHaveBeenCalledWith(['admin', 'orders'], { customerId: 7, page: 2 });
      expect(page.querySelector('.row a')?.getAttribute('href')).toBe('/admin/orders/31');
    });

    it('deactivates an account with a reason', async () => {
      await open('/admin/customers/7');
      await press('Deactivate the account');
      expect(isOpen()).toBe(true);

      await submit('dialog form');
      expect(patch).not.toHaveBeenCalled();
      expect(textOf(page.querySelector('[id="reason-error"]'))).toBeTruthy();

      fill('reason', ' Refuses every order ');
      await submit('dialog form');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', 7, 'status'], {
        isActive: false,
        reason: 'Refuses every order',
      });
      expect(isOpen()).toBe(false);
      expect(textOf(page.querySelector('.success'))).toBe('Saved.');
      expect(textOf(page.querySelector('.notice'))).toContain('Refuses every order');
      expect(buttons()).toEqual(['Activate the account']);
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('stays open when the server refuses', async () => {
      patch.mockReturnValue(throwError(() => new ApiError(422, 'customer_is_employee')));
      await open('/admin/customers/7');
      await press('Deactivate the account');
      fill('reason', 'Test');
      await submit('dialog form');

      expect(isOpen()).toBe(true);
      expect(textOf(page.querySelector('dialog [role="alert"]'))).toContain('an employee');
    });

    it('activates an account again', async () => {
      details = inactive;
      patch.mockReturnValue(of(active));
      await open('/admin/customers/7');
      await press('Activate the account');

      expect(patch).toHaveBeenCalledWith(['admin', 'customers', 7, 'status'], { isActive: true });
      expect(page.querySelector('.notice')).toBeNull();
      expect(buttons()).toEqual(['Deactivate the account']);
    });

    it('explains why the account of an employee has no button', async () => {
      details = { ...active, isEmployee: true };
      await open('/admin/customers/7');

      expect(buttons()).toEqual([]);
      expect(textOf(page.querySelector('main'))).toContain('This is the account of an employee');
    });

    it('only offers what the employee may do', async () => {
      permissions = ['dashboard.read', 'customers.read'];
      await open('/admin/customers/7');

      expect(buttons()).toEqual([]);
      expect(page.querySelector('app-order-rows')).toBeNull();
      expect(get).not.toHaveBeenCalledWith(['admin', 'orders'], expect.anything());
    });
  });
});
