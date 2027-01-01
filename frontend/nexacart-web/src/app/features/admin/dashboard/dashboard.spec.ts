import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { DashboardFigures } from '../../../core/insights/dashboard.models';
import { loginAs, productManager } from '../../../testing/users';

const full: DashboardFigures = {
  from: '2027-01-01',
  to: '2027-01-03',
  sales: {
    revenue: 300,
    paid: 400,
    refunded: 100,
    previousRevenue: 250.5,
    days: [
      { day: '2027-01-01', paid: 400, refunded: 0, revenue: 400, orders: 3 },
      { day: '2027-01-02', paid: 0, refunded: 0, revenue: 0, orders: 0 },
      { day: '2027-01-03', paid: 0, refunded: 100, revenue: -100, orders: 1 },
    ],
  },
  orders: { placed: 4, completed: 2, cancelled: 1, returned: 0, pending: 7 },
  recentOrders: [
    {
      id: '31',
      number: '270103-048213',
      status: 'Pending',
      paymentMethod: 'CashOnDelivery',
      isPaid: false,
      customerName: 'Sara Ali',
      customerId: '7',
      phoneNumber: '+201012345678',
      shipment: null,
      nextStatuses: ['Confirmed', 'Cancelled'],
      canCollectPayment: false,
      version: 'v3',
      governorateName: 'Cairo',
      governorateNameAr: 'القاهرة',
      itemCount: 2,
      grandTotal: 260,
      createdAt: '2027-01-03T10:00:00Z',
    },
  ],
  customers: { total: 12, new: 3 },
  activeProducts: 40,
  stock: { low: 5, out: 6 },
  topProducts: [
    { product: { id: '1', name: 'Shirt', nameAr: 'قميص' }, quantity: 8 },
    { product: { id: '2', name: 'Shoes', nameAr: null }, quantity: 2 },
  ],
};

const nothing: DashboardFigures = {
  from: full.from,
  to: full.to,
  sales: null,
  orders: null,
  recentOrders: null,
  customers: null,
  activeProducts: null,
  stock: null,
  topProducts: null,
};

type Call = (path: readonly (string | number)[], query?: unknown) => Observable<unknown>;

describe('dashboard', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answer: Observable<DashboardFigures>;
  const get = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    answer = of(full);
    get.mockReset().mockImplementation(() => answer);
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: { get, post: () => of(loginAs(productManager)) },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url = '/admin/dashboard'): Promise<void> {
    await TestBed.inject(SessionService).login({
      email: productManager.email,
      password: 'Passw0rd1',
    });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await harness.fixture.whenStable();
  }

  const textOf = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim() ?? null;
  const section = (heading: string) => page.querySelector(`[aria-labelledby="${heading}-heading"]`);
  const tiles = (heading: string) =>
    Object.fromEntries(
      [...(section(heading)?.querySelectorAll('.tiles a') ?? [])].map((tile) => [
        textOf(tile.querySelector('span')),
        [textOf(tile.querySelector('strong')), tile.getAttribute('href')],
      ]),
    );

  it('shows the numbers with links to what they count', async () => {
    await open();

    expect(get).toHaveBeenCalledWith(['admin', 'dashboard'], { days: 30 });
    expect(textOf(page.querySelector('.head p'))).toBe('1 Jan 2027 to 3 Jan 2027');
    expect(textOf(page.querySelector('.revenue strong'))).toContain('300');
    expect(textOf(page.querySelector('.change'))).toBe('+19.8% compared with the days before');
    expect(textOf(section('revenue'))).toContain('250.50');
    expect(tiles('period')).toEqual({
      'Orders placed': ['4', '/admin/orders?from=2027-01-01&to=2027-01-03'],
      'New customers': ['3', '/admin/customers'],
    });
    expect(tiles('now')).toEqual({
      'Waiting orders': ['7', '/admin/orders?status=Pending'],
      'Running out': ['5', '/admin/inventory?view=low'],
      'Out of stock': ['6', '/admin/inventory?view=low'],
      'Products for sale': ['40', '/admin/products'],
      'All customers': ['12', '/admin/customers'],
    });
    const cells = [...page.querySelectorAll('app-order-table .order > *')].map(textOf);
    expect(cells[0]).toContain('270103-048213');
    expect(cells.slice(1, 4)).toEqual([
      'Sara AliCairo',
      'Cash on delivery Not paid yet',
      'EGP 260Items: 2',
    ]);
    expect(cells[4]).toBe('Waiting for confirmation');
    // Only the list of all orders has buttons.
    expect(cells).toHaveLength(5);
  });

  it('shows what became of the orders', async () => {
    await open();

    const rows = [...section('outcomes')!.querySelectorAll('li')];
    expect(
      rows.map((row) => [
        textOf(row.firstElementChild),
        textOf(row.querySelector('strong')),
        row.querySelector<HTMLElement>('.share')!.style.inlineSize,
        row.querySelector('a')?.getAttribute('href') ?? null,
      ]),
    ).toEqual([
      ['Delivered', '2', '50%', '/admin/orders?status=Delivered&from=2027-01-01&to=2027-01-03'],
      ['In progress', '1', '25%', null],
      ['Cancelled', '1', '25%', '/admin/orders?status=Cancelled&from=2027-01-01&to=2027-01-03'],
      ['Returned', '0', '0%', '/admin/orders?status=Returned&from=2027-01-01&to=2027-01-03'],
    ]);
  });

  it.each([
    [200, '-50%', true],
    [0, null, false],
  ])('compares with %d pounds before', async (previousRevenue, text, less) => {
    answer = of({ ...full, sales: { ...full.sales!, revenue: 100, previousRevenue } });
    await open();

    expect(textOf(page.querySelector('.change b'))).toBe(text);
    expect(page.querySelector('.change')?.matches('.less') ?? false).toBe(less);
  });

  it('ranks the products', async () => {
    await open();

    const rows = [...page.querySelectorAll('ol li')];
    expect(rows.map(textOf)).toEqual(['ShirtSold: 8', 'ShoesSold: 2']);
    expect(rows.map((row) => row.querySelector<HTMLElement>('.share')!.style.inlineSize)).toEqual([
      '100%',
      '25%',
    ]);
  });

  it('shows a day of the chart, and all days as a table', async () => {
    await open();
    const days = page.querySelectorAll('.day');
    expect(days).toHaveLength(3);
    // From -200 to 400, in percent from below.
    const heights = [...page.querySelectorAll<HTMLElement>('.dot')].map((dot) =>
      Math.round(parseFloat(dot.style.insetBlockEnd)),
    );
    expect(heights).toEqual([100, 33, 17]);

    days[0].dispatchEvent(new Event('pointerenter'));
    await harness.fixture.whenStable();
    expect(textOf(page.querySelector('.readout'))).toContain('400');
    expect(textOf(page.querySelector('.readout'))).toContain('1 Jan 2027');
    expect(textOf(page.querySelector('.readout'))).toContain('Orders: 3');

    expect(page.querySelectorAll('app-sales-chart tbody tr')).toHaveLength(3);
    expect(textOf(page.querySelector('app-sales-chart tbody tr:last-child'))).toContain(
      '3 Jan 2027',
    );
  });

  it('keeps the old numbers until the new ones are here', async () => {
    await open();
    const later = new Subject<DashboardFigures>();
    answer = later;

    await TestBed.inject(Router).navigateByUrl('/admin/dashboard?days=7');
    harness.detectChanges();
    expect(get).toHaveBeenLastCalledWith(['admin', 'dashboard'], { days: 7 });
    expect(page.querySelector('.content')?.classList).toContain('loading');
    expect(textOf(page.querySelector('.revenue strong'))).toContain('300');

    later.next({ ...full, sales: { ...full.sales!, revenue: 77 } });
    later.complete();
    await harness.fixture.whenStable();
    expect(textOf(page.querySelector('.revenue strong'))).toContain('77');
    expect(textOf(page.querySelector('.periods [aria-current="page"]'))).toBe('7 days');
  });

  it('leaves out what the employee may not see', async () => {
    answer = of({ ...nothing, activeProducts: 40 });
    await open('/admin/dashboard?days=5');

    expect(get).toHaveBeenLastCalledWith(['admin', 'dashboard'], { days: 30 });
    expect([...page.querySelectorAll('main h2')].map(textOf)).toEqual(['Right now']);
    // Nothing here depends on the period.
    expect(page.querySelector('.periods')).toBeNull();
  });

  it('points to the menu when there is nothing to see', async () => {
    answer = of(nothing);
    await open();

    expect(textOf(page.querySelector('.content'))).toBe(
      'Choose what you want to do from the menu.',
    );
  });

  it('has no chart without money', async () => {
    answer = of({ ...full, sales: { ...full.sales!, revenue: 0, paid: 0, refunded: 0 } });
    await open();

    expect(page.querySelector('app-sales-chart')).toBeNull();
    expect(textOf(section('revenue'))).toContain('No money arrived in these days.');
  });

  it('can be tried again after an error', async () => {
    answer = throwError(() => new ApiError(500, 'unexpected'));
    await open();

    expect(page.querySelector('app-load-error')).not.toBeNull();
  });
});
