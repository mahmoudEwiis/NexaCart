import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { Permission } from '../../core/auth/models/auth.models';
import { SessionService } from '../../core/auth/services/session.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { Order, OrderItem } from '../../core/orders/order.models';
import { AdminReturn, ReturnRequest } from '../../core/orders/return.models';
import { customer, loginAs, productManager } from '../../testing/users';
import { answerQuestion, controlOf, shownToasts } from '../../testing/controls';

const shirt: OrderItem = {
  id: '1',
  variantId: '11',
  sku: 'SHIRT-S',
  productName: 'Shirt',
  productNameAr: null,
  variantDescription: 'Size: S',
  variantDescriptionAr: null,
  slug: null,
  image: null,
  unitPrice: 100,
  quantity: 3,
  lineTotal: 300,
  returnableQuantity: 2,
};
const delivered: Order = {
  id: '40',
  number: '270101-048213',
  status: 'Delivered',
  paymentMethod: 'CashOnDelivery',
  subtotal: 350,
  discountTotal: 0,
  shippingFee: 60,
  taxTotal: 0,
  grandTotal: 410,
  createdAt: '2027-01-01T10:00:00Z',
  items: [
    shirt,
    { ...shirt, id: '2', productName: 'Belt', returnableQuantity: 1 },
    { ...shirt, id: '3', productName: 'Socks', returnableQuantity: 0 },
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
  couponCode: null,
  history: [],
  shipment: null,
  canCancel: false,
  payBefore: null,
  onlinePayment: null,
  returnBefore: '2027-01-15T10:00:00Z',
  refunds: [],
};
const requested: ReturnRequest = {
  id: '6',
  orderId: '40',
  orderNumber: delivered.number,
  status: 'Requested',
  reason: 'WrongItem',
  comment: 'It is blue',
  answer: null,
  items: [
    {
      id: '61',
      orderItemId: '1',
      sku: 'SHIRT-S',
      productName: 'Shirt',
      productNameAr: null,
      variantDescription: 'Size: S',
      variantDescriptionAr: null,
      image: null,
      quantity: 2,
      value: 190,
      restockedQuantity: null,
    },
  ],
  itemsValue: 190,
  refundedAmount: 0,
  canCancel: true,
  createdAt: '2027-01-03T10:00:00Z',
};

describe('returns', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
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
            get: (path: Path, query?: object) => {
              const used = Object.entries(query ?? {}).filter(([, value]) => value !== undefined);
              return answer(
                `GET ${path.join('/')}` + (used.length ? `?${new URLSearchParams(used)}` : ''),
              );
            },
            post: (path: Path, body?: unknown) => answer(`POST ${path.join('/')}`, body),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const url = () => TestBed.inject(Router).url;
  const textOf = (selector: string) =>
    page.querySelector(selector)?.textContent.replace(/\s+/g, ' ').trim();
  const field = (name: string) => controlOf<HTMLSelectElement>(page, name)!;
  const posts = () => calls.filter((call) => /^POST (admin\/)?(returns|payments)/.test(call));

  function choose(name: string, index: number): void {
    field(name).selectedIndex = index;
    field(name).dispatchEvent(new Event('change'));
  }

  /** How many pieces of an item go back, with the arrow key. */
  function giveBack(itemId: number, pieces: number): void {
    for (let i = 0; i < pieces; i++) {
      field(`quantities.${itemId}`).dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }));
    }
  }

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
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

  const list = (...items: unknown[]) => ({
    items,
    page: 1,
    totalPages: 1,
    totalCount: items.length,
  });

  describe('of a customer', () => {
    const mine = 'GET returns?orderId=40&pageSize=100';

    beforeEach(() => {
      answers = {
        'POST auth/login': loginAs(customer),
        'POST cart/merge': { cart: null, changes: [] },
        'GET wishlist/product-ids': [],
        'GET orders/40': delivered,
        [mine]: list(),
        'POST returns': requested,
      };
    });

    it('start from the order', async () => {
      await open('/account/orders/40');
      expect(textOf('app-order-returns section')).toContain('You can return items until');
      await press('Return items');

      expect(url()).toBe('/account/orders/40/return');
      expect([...page.querySelectorAll('.item p .name')].map((name) => name.textContent)).toEqual([
        'Shirt',
        'Belt',
      ]);
      expect(field('quantities.1').getAttribute('aria-valuemax')).toBe('2');

      await submit('app-return-page form');
      expect(textOf('[id="reason-error"]')).toBe('Fill in this field.');
      choose('reason', 1);
      await submit('app-return-page form');
      expect(textOf('app-return-page p-message')).toBe('Choose at least one piece.');
      expect(posts()).toEqual([]);

      giveBack(1, 2);
      await submit('app-return-page form');
      expect(posts()).toEqual([
        'POST returns {"orderId":"40","reason":"WrongItem","comment":null,"items":[{"orderItemId":"1","quantity":2}]}',
      ]);
      expect(url()).toBe('/account/orders/40');
    });

    it('need words for another reason', async () => {
      await open('/account/orders/40/return');
      giveBack(2, 1);
      choose('reason', 4);
      await submit('app-return-page form');
      expect(textOf('[id="comment-error"]')).toBe('Fill in this field.');
      expect(posts()).toEqual([]);

      fill('comment', ' Too small ');
      await submit('app-return-page form');
      expect(posts()[0]).toContain('"reason":"Other","comment":"Too small"');
    });

    it('show what is left after a refusal', async () => {
      await open('/account/orders/40/return');
      giveBack(1, 2);
      choose('reason', 1);
      answers['POST returns'] = new ApiError(422, 'return_quantity_too_high');
      answers['GET orders/40'] = { ...delivered, items: [{ ...shirt, returnableQuantity: 1 }] };
      await submit('app-return-page form');

      expect(textOf('app-return-page p-message')).toContain("aren't that many pieces");
      expect(field('quantities.1').value).toBe('1');
      expect(field('quantities.2')).toBeNull();
    });

    it('are not possible after their time', async () => {
      answers['GET orders/40'] = { ...delivered, returnBefore: null };
      await open('/account/orders/40/return');
      expect(page.querySelector('app-return-page form')).toBeNull();
      expect(textOf('app-return-page')).toContain('Nothing of this order can be returned now.');

      await harness.navigateByUrl('/account/orders/40');
      await settle();
      expect(page.querySelector('app-order-page')).not.toBeNull();
      expect(page.querySelector('app-order-returns section')).toBeNull();
    });

    it('can be cancelled while they are open', async () => {
      answers['GET orders/40'] = { ...delivered, returnBefore: null };
      answers[mine] = list(requested);
      await open('/account/orders/40');
      expect(textOf('app-order-returns article')).toContain('Waiting for an answer');
      expect(textOf('app-order-returns article')).toContain('It is blue');

      answers['POST returns/6/cancel'] = requested;
      answers[mine] = list({ ...requested, status: 'Cancelled', canCancel: false });
      answers['GET orders/40'] = delivered;
      await press('Keep the items');
      await answerQuestion(true);
      await settle();

      expect(posts()).toEqual(['POST returns/6/cancel']);
      expect(textOf('app-return-status')).toBe('Cancelled');
      expect(textOf('app-order-returns section')).toContain('Return items');
    });
  });

  describe('of the store', () => {
    let permissions: readonly Permission[];
    const shown: AdminReturn = {
      return: requested,
      customer: { id: '7', fullName: 'Sara Ali', email: 'sara@example.com', phoneNumber: null },
      owed: 0,
      refundDue: false,
      version: 'v1',
    };
    const received: AdminReturn = {
      ...shown,
      return: { ...requested, status: 'Received', canCancel: false },
      owed: 190,
      refundDue: true,
      version: 'v3',
    };
    const payment = {
      id: 9,
      provider: 'Cash',
      status: 'Paid',
      amount: 410,
      refundable: 150,
      refundDue: false,
      paidAt: '2027-01-02T10:00:00Z',
      refunds: [],
    };

    beforeEach(() => {
      permissions = ['dashboard.read', 'orders.read', 'returns.manage', 'payments.refund'];
      answers = {
        get 'POST auth/login'() {
          return loginAs({ ...productManager, permissions });
        },
        'GET admin/returns?page=1': list(shown),
        'GET admin/returns/counts': { requested: 2, approved: 4, refundDue: 0 },
        'GET admin/returns/6': shown,
        'GET admin/orders/40': { order: delivered, payments: [payment] },
      };
    });

    it('are found by what they wait for', async () => {
      answers['GET admin/returns?status=Approved&page=1'] = list();
      answers['GET admin/returns?status=Received&refundDue=false&page=1'] = list();
      await open('/admin/returns');
      expect(textOf('.row')).toContain('Shirt Order 270101-048213');
      expect(textOf('.row')).toContain('Sara Ali Not what I ordered EGP 190');
      expect(page.querySelector('.row a')?.getAttribute('href')).toBe('/admin/returns/6');
      expect(textOf('app-status-tabs')).toBe(
        'All Waiting for an answer 2 On their way to us 4 Refund due 0 Finished Not accepted',
      );
      expect([...page.querySelectorAll('.hot')].map((count) => count.textContent)).toEqual(['2']);

      await press('On their way to us 4');
      expect(url()).toBe('/admin/returns?status=Approved');
      expect(textOf('app-admin-returns')).toContain('No returns here now.');
      await press('Finished');
      expect(calls).toContain('GET admin/returns?status=Received&refundDue=false&page=1');
    });

    describe('in the list', () => {
      const menu = () =>
        [...document.querySelectorAll('.p-menu-item-link')].map((item) => item.textContent.trim());

      async function openMenu(): Promise<void> {
        page.querySelector<HTMLElement>('app-row-menu button')!.click();
        await settle();
      }

      it('are approved', async () => {
        answers['POST admin/returns/6/approve'] = { ...shown, version: 'v2' };
        await open('/admin/returns');
        calls = [];
        await press('Approve');
        await submit('app-return-dialog form');

        expect(calls).toEqual([
          'POST admin/returns/6/approve {"answer":null,"version":"v1"}',
          'GET admin/returns?page=1',
          'GET admin/returns/counts',
        ]);
        expect(shownToasts()).toEqual(['The return of order 270101-048213 was saved.']);
        expect(document.activeElement?.id).toBe('return-6');
      });

      it('are rejected from the menu, also after the approval', async () => {
        const approved = { ...requested, status: 'Approved' as const };
        answers['GET admin/returns?page=1'] = list({
          ...shown,
          return: approved,
          customer: { ...shown.customer, phoneNumber: '+201012345678' },
        });
        await open('/admin/returns');
        expect(textOf('.next')).toBe('Receive');
        await openMenu();
        expect(menu()).toEqual([
          'View the return',
          'Open the order',
          "Copy the customer's number",
          'Reject the return',
        ]);
        document.querySelector<HTMLElement>('.p-menu .danger')!.click();
        await settle();
        fill('answer', 'It was worn');
        await submit('app-return-dialog form');
        expect(posts()).toEqual([
          'POST admin/returns/6/reject {"answer":"It was worn","version":"v1"}',
        ]);
      });

      it('give the money back', async () => {
        answers['GET admin/returns?refundDue=true&page=1'] = list(received);
        answers['POST admin/payments/9/refunds'] = { id: 1, status: 'Completed' };
        await open('/admin/returns?status=RefundDue');
        await press('Give money back');
        // No more than what is left of the payment.
        expect((field('amount') as unknown as HTMLInputElement).value).toBe('150');
        fill('reason', 'Return');
        await submit('app-refund-dialog form');

        expect(posts()).toEqual([
          'POST admin/payments/9/refunds {"amount":150,"reason":"Return","returnRequestId":"6"}',
        ]);
        expect(shownToasts()).toEqual(['The refund is done.']);
        expect(document.activeElement?.tagName).toBe('H1');
      });

      it('say when there is nothing to give back', async () => {
        answers['GET admin/returns?page=1'] = list(received);
        answers['GET admin/orders/40'] = { order: delivered, payments: [] };
        await open('/admin/returns');
        await press('Give money back');
        expect(shownToasts()[0]).toContain('There is no payment left to refund.');
        expect(page.querySelector('.p-dialog')).toBeNull();
      });

      it('have the rest of the money in the menu', async () => {
        answers['GET admin/returns?page=1'] = list({
          ...received,
          owed: 40,
          refundDue: false,
          return: { ...received.return, refundedAmount: 150 },
        });
        await open('/admin/returns');
        expect(textOf('td:nth-of-type(3)')).toContain('Refunded: EGP 150');
        expect(textOf('.row p-tag')).toBe('Refunded');
        expect(page.querySelector('.next')).toBeNull();
        await openMenu();
        expect(menu()).toEqual(['View the return', 'Open the order', 'Give money back']);
      });

      it('leave the money to others without the permission', async () => {
        permissions = ['dashboard.read', 'orders.read', 'returns.manage'];
        answers['GET admin/returns?page=1'] = list(received);
        await open('/admin/returns');
        expect(page.querySelector('.next')).toBeNull();
        await openMenu();
        expect(menu()).toEqual(['View the return', 'Open the order']);
      });
    });

    it('are approved or rejected', async () => {
      await open('/admin/returns/6');
      await press('Reject the return');
      await submit('app-return-dialog form');
      expect(textOf('[id="answer-error"]')).toBe('Fill in this field.');
      await press('Back');

      await press('Approve the return');
      answers['POST admin/returns/6/approve'] = {
        ...shown,
        return: { ...requested, status: 'Approved' },
        version: 'v2',
      };
      await submit('app-return-dialog form');
      expect(posts()).toEqual(['POST admin/returns/6/approve {"answer":null,"version":"v1"}']);
      expect(textOf('app-return-status')).toBe('Approved');
      expect(textOf('.buttons')).toContain('Receive the items');
    });

    it('put good pieces back into the stock', async () => {
      answers['GET admin/returns/6'] = { ...shown, return: { ...requested, status: 'Approved' } };
      answers['POST admin/returns/6/receive'] = received;
      await open('/admin/returns/6');
      await press('Receive the items');
      const pieces = field('restock.61') as unknown as HTMLInputElement;
      expect(pieces.value).toBe('2');
      pieces.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
      await submit('app-return-dialog form');

      expect(posts()).toEqual([
        'POST admin/returns/6/receive {"restock":[{"id":"61","quantity":1}],"version":"v1"}',
      ]);
      // The next step.
      expect(textOf('.buttons')).toContain('Give money back');
    });

    it('refund no more than what is left of the payment', async () => {
      answers['GET admin/returns/6'] = received;
      answers['POST admin/payments/9/refunds'] = { id: 1, status: 'Completed' };
      await open('/admin/returns/6');
      await press('Give money back');
      expect((field('amount') as unknown as HTMLInputElement).value).toBe('150');
      expect(textOf('app-refund-dialog')).toContain('Give the customer the cash first.');

      fill('reason', 'Return');
      answers['GET admin/returns/6'] = {
        ...received,
        owed: 0,
        refundDue: false,
        return: { ...received.return, refundedAmount: 190 },
      };
      await submit('app-refund-dialog form');
      expect(posts()).toEqual([
        'POST admin/payments/9/refunds {"amount":150,"reason":"Return","returnRequestId":"6"}',
      ]);
      expect(shownToasts()).toEqual(['The refund is done.']);
      expect(textOf('.buttons')).not.toContain('Give money back');
    });

    it('say when there is no money to give back', async () => {
      answers['GET admin/returns/6'] = received;
      answers['GET admin/orders/40'] = { order: delivered, payments: [] };
      await open('/admin/returns/6');
      expect(textOf('app-return-details')).toContain('There is no payment left to refund.');
    });

    it('leave the money to others without the permission', async () => {
      permissions = ['dashboard.read', 'orders.read', 'returns.manage'];
      answers['GET admin/returns/6'] = received;
      await open('/admin/returns/6');
      expect(textOf('.buttons')).toBe('Open the order');
      expect(calls).not.toContain('GET admin/orders/40');
    });
  });
});
