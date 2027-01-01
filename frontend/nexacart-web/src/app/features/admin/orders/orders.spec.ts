import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import {
  AdminOrder,
  AdminOrderCounts,
  AdminOrderSummary,
  AdminPayment,
} from '../../../core/orders/admin-order.models';
import { loginAs, productManager } from '../../../testing/users';
import { controlOf, shownToasts } from '../../../testing/controls';

const row: AdminOrderSummary = {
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

const counts: AdminOrderCounts = {
  toConfirm: 5,
  toPrepare: 8,
  toShip: 6,
  onTheWay: 21,
  cashDue: 3,
  refundDue: 0,
};

const processing: AdminOrder = {
  order: {
    id: '31',
    number: '270101-048213',
    status: 'Processing',
    paymentMethod: 'CashOnDelivery',
    items: [
      {
        id: '1',
        variantId: '11',
        sku: 'SHIRT-M',
        productName: 'Shirt',
        productNameAr: 'قميص',
        variantDescription: 'Size: M',
        variantDescriptionAr: 'المقاس: وسط',
        slug: 'shirt',
        image: null,
        unitPrice: 100,
        quantity: 2,
        lineTotal: 200,
        returnableQuantity: 0,
      },
    ],
    address: {
      recipientName: 'Mona Ali',
      phoneNumber: '+201112345678',
      governorateName: 'Cairo',
      governorateNameAr: 'القاهرة',
      city: 'Nasr City',
      street: 'Makram Ebeid',
      buildingNumber: '12',
      additionalDetails: null,
    },
    subtotal: 200,
    discountTotal: 0,
    couponCode: null,
    shippingFee: 60,
    taxTotal: 31.93,
    grandTotal: 260,
    createdAt: '2027-01-01T10:00:00Z',
    history: [],
    shipment: null,
    canCancel: true,
    payBefore: null,
    onlinePayment: null,
    returnBefore: null,
    refunds: [],
  },
  customer: {
    id: '7',
    fullName: 'Sara Ali',
    email: 'sara@example.com',
    phoneNumber: '+201012345678',
  },
  steps: [
    { status: 'Pending', note: null, userName: 'Sara Ali', createdAt: '2027-01-01T10:00:00Z' },
    { status: 'Processing', note: 'Gift wrap', userName: null, createdAt: '2027-01-01T11:00:00Z' },
  ],
  paidAt: null,
  nextStatuses: ['Shipped', 'Cancelled'],
  canCollectPayment: false,
  payments: [],
  version: 'v3',
};

const shipped: AdminOrder = {
  ...processing,
  order: {
    ...processing.order,
    status: 'Shipped',
    shipment: { carrierName: 'Fast', trackingNumber: 'F-1' },
  },
  nextStatuses: ['Delivered', 'Returned'],
  version: 'v4',
};
const delivered: AdminOrder = {
  ...shipped,
  order: { ...shipped.order, status: 'Delivered' },
  nextStatuses: [],
  canCollectPayment: true,
  version: 'v5',
};

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('orders of the store', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let details: AdminOrder;
  let list: readonly AdminOrderSummary[];
  let permissions: readonly Permission[];
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();
  const patch = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    permissions = ['dashboard.read', 'orders.read', 'orders.update-status'];
    details = processing;
    list = [row, { ...row, id: '30', status: 'Delivered', isPaid: true, nextStatuses: [] }];
    get
      .mockReset()
      .mockImplementation((path) =>
        of(
          path[2] === 'counts'
            ? counts
            : path.length === 3
              ? details
              : { items: list, page: 1, totalPages: 1, totalCount: list.length },
        ),
      );
    post
      .mockReset()
      .mockImplementation((path) =>
        of(
          path[0] === 'auth'
            ? loginAs({ ...productManager, permissions })
            : { ...delivered, paidAt: '2027-01-05T10:00:00Z', canCollectPayment: false },
        ),
      );
    put.mockReset().mockReturnValue(of(shipped));
    patch.mockReset().mockReturnValue(of(shipped));

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, put, patch } },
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

  const lastList = () => get.mock.calls.filter(([path]) => path.length === 2).at(-1)![1];
  const url = () => TestBed.inject(Router).url;
  const textOf = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim() ?? null;
  const field = (name: string) => controlOf<HTMLInputElement>(page, name);
  const errorOf = (name: string) => textOf(page.querySelector(`[id="${name}-error"]`));
  const isOpen = () => page.querySelector('.p-dialog') !== null;
  const buttons = () =>
    [...page.querySelectorAll('app-order-details > .buttons button')].map(textOf);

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
    it('shows who ordered what', async () => {
      await open('/admin/orders');

      const rows = [...page.querySelectorAll('.order')].map(textOf);
      expect(rows[0]).toContain('270101-048213');
      expect(rows[0]).toContain('Sara AliCairo');
      expect(rows[0]).toContain('Items: 2');
      expect(rows[0]).toContain('Being prepared');
      expect(rows[0]).toContain('Not paid yet');
      expect(rows[1]).toContain('Paid');
      expect(page.querySelector('.order a')?.getAttribute('href')).toBe('/admin/orders/31');
    });

    it('is found by the filters in the address', async () => {
      await open(
        '/admin/orders?search=sara&status=Shipped&payment=Online&from=2027-01-02&to=2027-01-01&page=2',
      );
      const filter = {
        search: 'sara',
        paymentMethod: 'Online',
        fromDate: new Date(2027, 0, 1).toISOString(),
        // The last day counts too.
        toDate: new Date(2027, 0, 3).toISOString(),
      };
      expect(get).toHaveBeenCalledWith(['admin', 'orders'], {
        ...filter,
        status: 'Shipped',
        page: 2,
      });
      expect(get).toHaveBeenCalledWith(['admin', 'orders', 'counts'], filter);

      fill('search', ' 048213 ');
      fill('payment', 'CashOnDelivery');
      fill('from', '');
      fill('to', '');
      await submit('search form');
      expect(url()).toBe('/admin/orders?status=Shipped&search=048213&payment=CashOnDelivery');
    });

    it('has a tab for every step, with how many wait for it', async () => {
      await open('/admin/orders');
      const tabs = () => [...page.querySelectorAll('app-status-tabs a')].map(textOf);
      expect(tabs()).toEqual([
        'All',
        'To confirm 5',
        'To prepare 8',
        'To ship 6',
        'On the way 21',
        'Cash to collect 3',
        'Refund due 0',
      ]);
      // Nothing has to be refunded, so that one doesn't stand out.
      expect([...page.querySelectorAll('.hot')].map(textOf)).toEqual(['5', '3']);

      await press('To confirm 5');
      expect(url()).toBe('/admin/orders?status=ToConfirm');
      // The others are confirmed by their payment.
      expect(lastList()).toMatchObject({ status: 'Pending', paymentMethod: 'CashOnDelivery' });
      expect(field('payment')).toBeNull();
    });

    it('also shows a status without a step, as the dashboard asks for', async () => {
      await open('/admin/orders?status=Cancelled');
      expect(textOf(page.querySelector('app-status-tabs [aria-current]'))).toBe('Cancelled');
      expect(lastList()).toMatchObject({ status: 'Cancelled' });
    });

    it('has a list of the cash to collect', async () => {
      list = [];
      await open('/admin/orders');
      await press('Cash to collect 3');

      expect(url()).toBe('/admin/orders?status=CashDue');
      expect(lastList()).toMatchObject({ cashDue: true });
      expect(lastList()).not.toHaveProperty('status');
      expect(field('payment')).toBeNull();
      expect(textOf(page.querySelector('app-admin-orders'))).toContain(
        'There is no cash to collect.',
      );

      fill('search', 'sara');
      await submit('search form');
      expect(url()).toBe('/admin/orders?status=CashDue&search=sara');
      await press('Clear');
      expect(url()).toBe('/admin/orders?status=CashDue');
    });

    describe('moves an order on', () => {
      const rowOf = (index: number) => page.querySelectorAll<HTMLElement>('.order')[index];
      const labels = (index: number) =>
        [...rowOf(index).querySelectorAll('.actions button')].map(
          (button) => button.getAttribute('aria-label') ?? textOf(button),
        );
      const asked = () => get.mock.calls.map(([path]) => path.join('/'));
      const menu = () =>
        [...document.querySelectorAll<HTMLElement>('.p-menu-item-link')].map(textOf);

      async function openMenu(index = 0): Promise<void> {
        rowOf(index).querySelector<HTMLElement>('app-row-menu button')!.click();
        await settle();
      }

      async function choose(label: string): Promise<void> {
        [...document.querySelectorAll<HTMLElement>('.p-menu-item-link')]
          .find((item) => textOf(item) === label)!
          .click();
        await settle();
      }

      it('with the step that comes next', async () => {
        list = [
          row,
          { ...row, id: '1', status: 'Pending', nextStatuses: ['Confirmed', 'Cancelled'] },
          { ...row, id: '2', status: 'Delivered', nextStatuses: [], canCollectPayment: true },
          {
            ...row,
            id: '3',
            status: 'Pending',
            paymentMethod: 'Online',
            nextStatuses: ['Cancelled'],
          },
        ];
        await open('/admin/orders');

        expect([0, 1, 2, 3].map(labels)).toEqual([
          ['Ship', 'More actions'],
          ['Confirm', 'More actions'],
          ['Record the cash', 'More actions'],
          ['More actions'],
        ]);
        expect(textOf(rowOf(2))).toContain('Not collected yet');
        expect(textOf(rowOf(3))).toContain('Waiting for payment');
        expect(textOf(rowOf(3))).toContain('The customer has to pay first');
      });

      it('and asks for the list again', async () => {
        await open('/admin/orders');
        get.mockClear();
        await press('Ship');
        fill('shipment.carrierName', 'Fast');
        await submit('app-order-dialog form');

        expect(patch).toHaveBeenCalledExactlyOnceWith(['admin', 'orders', '31', 'status'], {
          status: 'Shipped',
          note: null,
          shipment: { carrierName: 'Fast', trackingNumber: null },
          version: 'v3',
        });
        expect(shownToasts()).toEqual(['Order 270101-048213 was saved.']);
        expect(asked().sort()).toEqual(['admin/orders', 'admin/orders/counts']);
        expect(document.activeElement?.id).toBe('order-31');
      });

      it('and leaves a page that is empty now', async () => {
        list = [row];
        await open('/admin/orders?status=Processing&page=2');
        await press('Ship');
        fill('shipment.carrierName', 'Fast');
        await submit('app-order-dialog form');

        expect(url()).toBe('/admin/orders?status=Processing&page=1');
        expect(document.activeElement?.tagName).toBe('H1');
      });

      it('unless somebody else was faster', async () => {
        await open('/admin/orders');
        await press('Ship');
        patch.mockReturnValue(throwError(() => new ApiError(409, 'order_changed')));
        fill('shipment.carrierName', 'Fast');
        await submit('app-order-dialog form');
        expect(textOf(page.querySelector('.p-dialog [role="alert"]'))).toContain(
          'Someone else changed',
        );

        list = [{ ...row, status: 'Cancelled', nextStatuses: [] }];
        await press('Back');
        expect(labels(0)).toEqual(['More actions']);
        expect(shownToasts()).toEqual([]);
      });

      it('and has the rest in a menu', async () => {
        permissions = [...permissions, 'customers.read'];
        list = [
          {
            ...row,
            status: 'Shipped',
            nextStatuses: ['Delivered', 'Returned'],
            shipment: { carrierName: 'Fast', trackingNumber: 'F-1' },
          },
        ];
        await open('/admin/orders');
        await openMenu();
        expect(menu()).toEqual([
          'View the order',
          "Copy the customer's number",
          'Invoice',
          'All orders of the customer',
          'Correct the shipment',
          'Mark as returned',
        ]);
        expect(textOf(document.querySelector('.p-menu .danger'))).toBe('Mark as returned');

        await choose('Correct the shipment');
        expect(field('shipment.trackingNumber')!.value).toBe('F-1');
        await submit('app-order-dialog form');
        expect(put).toHaveBeenCalledWith(['admin', 'orders', '31', 'shipment'], {
          shipment: { carrierName: 'Fast', trackingNumber: 'F-1' },
          version: 'v3',
        });
      });

      it('copies the number as people dial it', async () => {
        const writeText = vi.fn().mockResolvedValue(undefined);
        Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
        await open('/admin/orders');
        await openMenu();
        await choose("Copy the customer's number");
        expect(writeText).toHaveBeenCalledWith('01012345678');
        expect(shownToasts()).toEqual(['01012345678 was copied']);
      });

      it('only with the permission', async () => {
        permissions = ['dashboard.read', 'orders.read'];
        await open('/admin/orders');
        expect(labels(0)).toEqual(['More actions']);
        await openMenu();
        expect(menu()).toEqual(['View the order', "Copy the customer's number", 'Invoice']);
      });
    });
  });

  it('has a list of the refunds that are due', async () => {
    list = [];
    await open('/admin/orders');
    await press('Refund due 0');

    expect(url()).toBe('/admin/orders?status=RefundDue');
    expect(lastList()).toMatchObject({ refundDue: true });
    expect(field('payment')).not.toBeNull();
    expect(page.textContent).toContain('There is nothing to refund.');
  });

  describe('refunds', () => {
    const paid: AdminPayment = {
      id: '9',
      provider: 'Fake',
      status: 'Paid',
      amount: 260,
      refundable: 200,
      refundDue: true,
      paidAt: '2027-01-01T10:05:00Z',
      refunds: [
        {
          id: '3',
          returnRequestId: null,
          amount: 60,
          reason: 'Late delivery',
          status: 'Completed',
          userName: 'Omar',
          createdAt: '2027-01-03T10:00:00Z',
        },
      ],
    };
    const failed: AdminPayment = { ...paid, id: '8', status: 'Failed', refundable: 0, refunds: [] };
    const calls = () => post.mock.calls.filter(([path]) => path[0] === 'admin');

    beforeEach(() => {
      permissions = ['dashboard.read', 'orders.read', 'payments.refund'];
      details = { ...processing, payments: [{ ...failed, refundDue: false }, paid] };
    });

    it('show what was paid and given back', async () => {
      await open('/admin/orders/31');

      const [first, second] = [...page.querySelectorAll('.payment')].map(textOf);
      expect(first).toContain("The payment didn't go through");
      expect(first).not.toContain('Give money back');
      for (const part of ['EGP 260', 'Refund due', 'EGP 60', 'Late delivery', 'Omar']) {
        expect(second).toContain(part);
      }
    });

    it('give back a part, and use the same key after a lost answer', async () => {
      await open('/admin/orders/31');
      await press('Give money back');
      expect(field('amount')!.value).toBe('200');
      fill('amount', '200.01');
      await submit('app-refund-dialog form');
      expect(errorOf('amount')).toContain('more than what can still be given back');
      expect(errorOf('reason')).toBe('Fill in this field.');
      expect(calls()).toEqual([]);

      fill('amount', '50.5');
      fill('reason', ' Broken ');
      post.mockReturnValueOnce(throwError(() => new ApiError(0, 'network_error')));
      await submit('app-refund-dialog form');
      expect(isOpen()).toBe(true);
      post.mockReturnValueOnce(of({ ...paid.refunds[0], status: 'Pending' }));
      await submit('app-refund-dialog form');

      expect(calls()).toHaveLength(2);
      expect(calls()[1].slice(0, 2)).toEqual([
        ['admin', 'payments', '9', 'refunds'],
        { amount: 50.5, reason: 'Broken', returnRequestId: null },
      ]);
      const keys = calls().map((call) => (call as unknown[])[2]);
      expect(keys[0]).toEqual(keys[1]);
      expect(isOpen()).toBe(false);
      expect(shownToasts()[0]).toContain("didn't answer yet");
    });

    it('say when the provider refuses', async () => {
      await open('/admin/orders/31');
      await press('Give money back');
      fill('reason', 'Broken');
      post.mockReturnValueOnce(of({ ...paid.refunds[0], status: 'Failed' }));
      await submit('app-refund-dialog form');

      expect(shownToasts()[0]).toContain('nothing was given');
    });

    it('need their own permission', async () => {
      permissions = ['dashboard.read', 'orders.read', 'orders.update-status'];
      await open('/admin/orders/31');

      expect(page.querySelectorAll('.payment')).toHaveLength(2);
      expect(page.querySelectorAll('.payment button')).toHaveLength(0);
    });
  });

  describe('details', () => {
    it('show everything about the order', async () => {
      await open('/admin/orders/31');

      const text = textOf(page.querySelector('app-order-details'))!;
      for (const part of [
        'SHIRT-M',
        'sara@example.com',
        '01012345678',
        'Mona Ali',
        'Gift wrap',
        'The system',
        'Not paid yet',
      ]) {
        expect(text).toContain(part);
      }
      expect(buttons()).toEqual(['Ship the order', 'Cancel the order']);
      // Employees don't shop here.
      expect(page.querySelector('app-order-items a')).toBeNull();
    });

    it('can only be changed with the permission', async () => {
      permissions = ['dashboard.read', 'orders.read'];
      details = shipped;
      await open('/admin/orders/31');

      expect(buttons()).toEqual([]);
      expect(textOf(page.querySelector('app-shipment-lines'))).toBe('Fast Tracking number: F-1');
      expect(textOf(page.querySelector('main'))).not.toContain('Correct the shipment F');
      expect(page.querySelectorAll('app-order-details section button')).toHaveLength(0);
    });
  });

  it('has an invoice for employees too', async () => {
    await open('/admin/orders/31');
    expect(page.querySelector('app-order-details a[href$="/invoice"]')?.getAttribute('href')).toBe(
      '/admin/orders/31/invoice',
    );
    await press('Invoice');

    expect(get).toHaveBeenLastCalledWith(['admin', 'orders', '31']);
    expect(textOf(page.querySelector('app-invoice'))).toContain('270101-048213');
    expect(page.querySelector('.toolbar a')?.getAttribute('href')).toBe('/admin/orders/31');
  });

  describe('changing an order', () => {
    it('ships it with a carrier', async () => {
      await open('/admin/orders/31');
      await press('Ship the order');
      await submit('app-order-dialog form');
      expect(errorOf('shipment.carrierName')).toBe('Fill in this field.');
      expect(patch).not.toHaveBeenCalled();

      fill('shipment.carrierName', ' Fast ');
      fill('note', ' ');
      await submit('app-order-dialog form');

      expect(patch).toHaveBeenCalledExactlyOnceWith(['admin', 'orders', '31', 'status'], {
        status: 'Shipped',
        note: null,
        shipment: { carrierName: 'Fast', trackingNumber: null },
        version: 'v3',
      });
      expect(isOpen()).toBe(false);
      expect(buttons()).toEqual(['Mark as delivered', 'Mark as returned']);
      expect(shownToasts()).toEqual(['Saved.']);
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('needs a reason to cancel it', async () => {
      await open('/admin/orders/31');
      await press('Cancel the order');
      expect(field('shipment.carrierName')).toBeNull();
      await submit('app-order-dialog form');
      expect(errorOf('note')).toBe('Fill in this field.');

      fill('note', ' Out of reach ');
      await submit('app-order-dialog form');
      expect(patch.mock.calls[0][1]).toEqual({
        status: 'Cancelled',
        note: 'Out of reach',
        shipment: null,
        version: 'v3',
      });
    });

    it('goes on after the reason was needed', async () => {
      await open('/admin/orders/31');
      await press('Cancel the order');
      await submit('app-order-dialog form');
      details = { ...processing, nextStatuses: ['Confirmed'] };
      await press('Back');
      await press('Confirm the order');
      await submit('app-order-dialog form');

      expect(patch.mock.calls[0][1]).toMatchObject({ status: 'Confirmed', note: null });
    });

    it('shows the order again when somebody else was faster', async () => {
      await open('/admin/orders/31');
      await press('Ship the order');
      patch.mockReturnValue(throwError(() => new ApiError(409, 'order_changed')));
      fill('shipment.carrierName', 'Fast');
      await submit('app-order-dialog form');

      expect(textOf(page.querySelector('.p-dialog [role="alert"]'))).toContain(
        'Someone else changed',
      );
      expect(isOpen()).toBe(true);

      details = {
        ...processing,
        nextStatuses: [],
        order: { ...processing.order, status: 'Cancelled' },
      };
      await press('Back');
      expect(buttons()).toEqual([]);
      expect(textOf(page.querySelector('app-order-status'))).toBe('Cancelled');
      expect(shownToasts()).toEqual([]);
    });

    it('corrects the shipment', async () => {
      details = shipped;
      await open('/admin/orders/31');
      await press('Correct the shipment');
      expect(field('shipment.carrierName')!.value).toBe('Fast');
      expect(field('note')).toBeNull();

      fill('shipment.trackingNumber', 'F-2');
      await submit('app-order-dialog form');
      expect(put).toHaveBeenCalledWith(['admin', 'orders', '31', 'shipment'], {
        shipment: { carrierName: 'Fast', trackingNumber: 'F-2' },
        version: 'v4',
      });
    });

    it('records the cash', async () => {
      details = delivered;
      await open('/admin/orders/31');
      expect(buttons()).toEqual(['Record the cash']);
      await press('Record the cash');
      expect(page.querySelectorAll('app-order-dialog :is(input, textarea)')).toHaveLength(0);
      await submit('app-order-dialog form');

      expect(post).toHaveBeenLastCalledWith(['admin', 'orders', '31', 'cash-collection'], {
        version: 'v5',
      });
      expect(buttons()).toEqual([]);
      expect(textOf(page.querySelector('app-order-details'))).toContain('Paid: ');
    });
  });
});
