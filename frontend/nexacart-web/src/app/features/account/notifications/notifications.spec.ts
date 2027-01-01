import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Notification } from '../../../core/notifications/notification.models';
import { customer, loginAs } from '../../../testing/users';

const notification = (id: string, changes: Partial<Notification> = {}): Notification => ({
  id,
  type: 'OrderShipped',
  orderId: '40',
  orderNumber: '270101-048213',
  isRead: false,
  createdAt: '2027-01-02T10:00:00Z',
  ...changes,
});
const pageOf = (items: readonly Notification[], page = 1, totalPages = 1) => ({
  items,
  page,
  pageSize: 20,
  totalCount: items.length + (totalPages - 1) * 20,
  totalPages,
});

describe('notifications', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  /** By method and path. An error is thrown. */
  let answers: Record<string, unknown>;
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    answers = {
      'POST auth/login': loginAs(customer),
      'POST cart/merge': { cart: null, changes: [] },
      'GET notifications/unread': { unreadCount: 2 },
      'GET notifications': pageOf([
        notification('9'),
        notification('8', { type: 'OrderNotPaid', orderId: '39', orderNumber: '270101-000001' }),
        notification('7', { type: 'OrderConfirmed', isRead: true }),
      ]),
    };
    const answer =
      (method: string) =>
      (path: readonly (string | number)[], extra?: unknown): Observable<unknown> => {
        const call = `${method} ${path.join('/')}`;
        if (path[0] === 'notifications') {
          calls.push(extra ? `${call} ${JSON.stringify(extra)}` : call);
        }
        const result = answers[call];
        return result instanceof Observable
          ? result
          : result instanceof Error
            ? throwError(() => result)
            : of(result);
      };
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get: answer('GET'), post: answer('POST') } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  afterEach(() => vi.useRealTimers());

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

  const bell = () => page.querySelector<HTMLElement>('header a[href="/account/notifications"]');
  const cards = () => [...page.querySelectorAll('app-notifications li')];
  const readAll = () => page.querySelector<HTMLButtonElement>('app-notifications header button');

  it('are counted in the header, but not for guests', async () => {
    await open('/cart', false);
    expect(bell()).toBeNull();
    expect(calls).toEqual([]);

    await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
    await settle();
    expect(bell()?.getAttribute('aria-label')).toBe('Notifications, unread: 2');
    expect(bell()?.querySelector('.count')?.textContent).toBe('2');
  });

  it('lead to their orders and say what is new', async () => {
    await open('/account/notifications');

    expect(cards().map((card) => card.querySelector('a')?.textContent.trim())).toEqual([
      'Your order 270101-048213 is on its way',
      "Your order 270101-000001 was cancelled, because it wasn't paid in time",
      'Your order 270101-048213 is confirmed',
    ]);
    expect(cards().map((card) => card.querySelector('a')?.getAttribute('href'))).toEqual([
      '/account/orders/40',
      '/account/orders/39',
      '/account/orders/40',
    ]);
    expect(cards().map((card) => card.querySelector('p-tag')?.textContent)).toEqual([
      'New',
      'New',
      undefined,
    ]);
  });

  it('can all be read at once', async () => {
    await open('/account/notifications');
    answers['POST notifications/read'] = { unreadCount: 0 };
    answers['GET notifications'] = pageOf([notification('9', { isRead: true })]);
    calls = [];
    readAll()?.click();
    await settle();

    expect(calls).toEqual([
      'POST notifications/read {"lastId":"9"}',
      'GET notifications {"page":1}',
    ]);
    expect(readAll()).toBeNull();
    expect(page.querySelector('app-notifications p-tag')).toBeNull();
    expect(bell()?.getAttribute('aria-label')).toBe('Notifications');
    expect(document.activeElement?.textContent).toBe('Notifications');
  });

  it('stay unread when that fails', async () => {
    await open('/account/notifications');
    answers['POST notifications/read'] = new ApiError(0, 'network_error');
    readAll()?.click();
    await settle();

    expect(page.querySelector('[role="alert"]')).not.toBeNull();
    expect(readAll()).not.toBeNull();
    expect(bell()?.querySelector('.count')?.textContent).toBe('2');
  });

  it('are read by looking at the order', async () => {
    answers['GET orders/40'] = new ApiError(404, 'order_not_found');
    await open('/account/orders/40');
    expect(calls).toEqual(['GET notifications/unread']);

    answers['POST notifications/orders/40/read'] = { unreadCount: 1 };
    answers['GET orders/40'] = {
      id: 40,
      number: '270101-048213',
      status: 'Shipped',
      history: [],
      paymentMethod: 'CashOnDelivery',
      items: [],
      address: {},
      refunds: [],
      createdAt: '2027-01-01T10:00:00Z',
    };
    page.querySelector<HTMLButtonElement>('app-load-error button')?.click();
    await settle();
    expect(calls.at(-1)).toBe('POST notifications/orders/40/read');
    expect(bell()?.querySelector('.count')?.textContent).toBe('1');
  });

  it('are counted again after a while', async () => {
    await open('/account/notifications');
    const unread = () => calls.filter((call) => call === 'GET notifications/unread').length;
    document.dispatchEvent(new Event('visibilitychange'));
    expect(unread()).toBe(1);

    vi.useFakeTimers({ toFake: ['Date'], now: Date.now() + 61_000 });
    answers['GET notifications/unread'] = { unreadCount: 120 };
    document.dispatchEvent(new Event('visibilitychange'));
    await settle();
    expect(unread()).toBe(2);
    expect(bell()?.querySelector('.count')?.textContent).toBe('99+');
  });

  it('say when there are none', async () => {
    answers['GET notifications'] = pageOf([]);
    answers['GET notifications/unread'] = new ApiError(0, 'network_error');
    await open('/account/notifications');
    expect(page.querySelector('app-notifications')?.textContent).toContain('Nothing here yet.');
    expect(bell()?.getAttribute('aria-label')).toBe('Notifications');
    expect(TestBed.inject(Router).url).toBe('/account/notifications');
  });
});
