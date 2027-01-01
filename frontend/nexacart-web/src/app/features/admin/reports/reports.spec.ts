import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService, DownloadedFile } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Report } from '../../../core/insights/report.models';
import { controlOf, shownToasts } from '../../../testing/controls';
import { loginAs, productManager } from '../../../testing/users';

const sales: Report = {
  title: 'Sales',
  from: '2027-01-01',
  to: '2027-01-30',
  columns: [
    { title: 'Day', type: 'Day' },
    { title: 'Orders placed', type: 'Number' },
    { title: 'Note', type: 'Text' },
    { title: 'Revenue', type: 'Money' },
  ],
  rows: {
    items: [
      ['2027-01-01', 12345, 'a', 100.5],
      ['2027-01-02', 0, null, -60],
    ],
    page: 1,
    totalCount: 30,
    totalPages: 2,
  },
  keys: ['2027-01-01', '2027-01-02'],
  totals: [null, 12400, null, 900],
  sales: {
    current: {
      from: '2027-01-01',
      to: '2027-01-30',
      revenue: 900,
      refunded: 60,
      refundedOrders: 2,
      orders: 12,
      averageOrder: 250,
    },
    previous: {
      from: '2026-12-02',
      to: '2026-12-31',
      revenue: 1000,
      refunded: 0,
      refundedOrders: 0,
      orders: 12,
      averageOrder: null,
    },
    days: [
      { day: '2027-01-01', paid: 100.5, refunded: 0, revenue: 100.5, orders: 3 },
      { day: '2027-01-02', paid: 0, refunded: 60, revenue: -60, orders: 0 },
    ],
  },
};

const ALL: readonly Permission[] = [
  'dashboard.read',
  'reports.sales',
  'reports.products',
  'reports.inventory',
  'customers.read',
  'orders.read',
];

type Call = (path: readonly (string | number)[], query?: unknown) => Observable<unknown>;

describe('reports', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answer: Observable<Report>;
  let permissions: readonly Permission[];
  const get = vi.fn<Call>();
  const download = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    answer = of(sales);
    permissions = ALL;
    get.mockReset().mockImplementation(() => answer);
    download.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get,
            download,
            post: () => of(loginAs({ ...productManager, permissions })),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  afterEach(() => vi.restoreAllMocks());

  async function open(url = '/admin/reports'): Promise<void> {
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
  const cells = (row: string) => [...page.querySelectorAll(`${row} > *`)].map(textOf);
  const names = () => [...page.querySelectorAll('.types a')].map(textOf);

  const buttonOf = (text: string) =>
    [...page.querySelectorAll('button')].find((button) => textOf(button) === text)!;

  async function choose(from: string, to: string): Promise<void> {
    if (!page.querySelector('form')) {
      buttonOf('Choose the days').click();
      await harness.fixture.whenStable();
    }
    for (const [name, value] of [
      ['from', from],
      ['to', to],
    ]) {
      const input = controlOf(page, name)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await harness.fixture.whenStable();
  }

  it('shows a report with the totals of all pages', async () => {
    await open();

    expect(get).toHaveBeenCalledWith(['admin', 'reports', 'sales'], { language: 'en', page: 1 });
    expect(cells('thead tr')).toEqual(['Day', 'Orders placed', 'Note', 'Revenue', 'Orders']);
    const [first, second] = [cells('tbody tr:first-child'), cells('tbody tr:last-child')];
    expect(first.slice(0, 3)).toEqual(['1 Jan 2027', '12,345', 'a']);
    expect(first[3]).toContain('100.50');
    expect(second[2]).toBe('');
    expect(cells('tfoot tr').slice(0, 3)).toEqual(['Total', '12,400', '']);
    expect(textOf(page.querySelector('.header [role="status"]'))).toBe(
      '1 Jan 2027 to 30 Jan 2027 · Rows: 30',
    );
    expect(page.querySelector('form')).toBeNull();
    buttonOf('Choose the days').click();
    await harness.fixture.whenStable();
    expect(controlOf(page, 'from')?.value).toBe('2027-01-01');
  });

  it('offers only the reports that the employee may see', async () => {
    permissions = ['dashboard.read', 'reports.sales'];
    await open('/admin/reports?type=customers');

    // The customers need another permission as well.
    expect(names()).toEqual(['Sales', 'Orders', 'Coupons']);
    expect(get).toHaveBeenLastCalledWith(['admin', 'reports', 'sales'], expect.anything());
  });

  it('asks for the chosen days, and keeps them in other reports', async () => {
    await open('/admin/reports?page=2');
    await choose('2026-12-31', '2026-12-01');

    expect(TestBed.inject(Router).url).toBe(
      '/admin/reports?type=sales&from=2026-12-01&to=2026-12-31',
    );
    expect(get).toHaveBeenLastCalledWith(['admin', 'reports', 'sales'], {
      from: '2026-12-01',
      to: '2026-12-31',
      language: 'en',
      page: 1,
    });
    expect(page.querySelectorAll('.types a')[1].getAttribute('href')).toBe(
      '/admin/reports?type=orders&from=2026-12-01&to=2026-12-31',
    );
  });

  it('has ready periods, which other reports keep', async () => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2027-03-15T10:00:00Z') });
    try {
      await open('/admin/reports?period=last-month');
    } finally {
      vi.useRealTimers();
    }

    expect(get).toHaveBeenLastCalledWith(['admin', 'reports', 'sales'], {
      from: '2027-02-01',
      to: '2027-02-28',
      language: 'en',
      page: 1,
    });
    expect(textOf(page.querySelector('app-status-tabs [aria-current]'))).toBe('Last month');
    expect(page.querySelectorAll('.types a')[1].getAttribute('href')).toBe(
      '/admin/reports?period=last-month&type=orders',
    );
  });

  it('leaves chosen days for a ready period', async () => {
    await open('/admin/reports?from=2026-12-01&to=2026-12-31&page=2');
    expect(page.querySelector('app-status-tabs [aria-current]')).toBeNull();
    expect(page.querySelector('form')).not.toBeNull();

    page.querySelector<HTMLAnchorElement>('app-status-tabs a')!.click();
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/admin/reports?period=week');
    expect(page.querySelector('form')).toBeNull();
  });

  it('compares the sales with the days before', async () => {
    await open();

    const [revenue, orders, average, refunded] = [
      ...page.querySelectorAll('app-sales-figures li'),
    ].map(textOf);
    expect(revenue).toContain('-10% compared with the days before');
    expect(orders).toBe('Orders placed12The same as the days before');
    expect(average).toContain('Nothing to compare with');
    expect(refunded).toContain('Orders: 2');
    expect(textOf(page.querySelector('app-sales-figures'))).toContain(
      'Compared with 2 Dec 2026 to 31 Dec 2026.',
    );
    expect(page.querySelector('app-sales-chart')).not.toBeNull();
    expect(page.querySelector('details')).toBeNull();
  });

  it('leads from a day to its orders', async () => {
    await open();
    // There are none on the second day.
    const links = [...page.querySelectorAll('tbody a')];
    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/admin/orders?from=2027-01-01&to=2027-01-01',
    ]);
    expect(textOf(links[0])).toBe('Orders of the day 1 Jan 2027');
  });

  it('leads from other rows to what they are about', async () => {
    answer = of({ ...sales, keys: ['5', null], sales: null });
    await open('/admin/reports?type=orders');
    const links = () =>
      [...page.querySelectorAll('tbody a')].map((link) => link.getAttribute('href'));
    expect(links()).toEqual(['/admin/orders/5']);
    expect(page.querySelector('app-sales-figures')).toBeNull();

    // This employee may not open products.
    await TestBed.inject(Router).navigateByUrl('/admin/reports?type=products');
    await harness.fixture.whenStable();
    expect(links()).toEqual([]);
  });

  it('prints all rows, and then shows the page again', async () => {
    await open('/admin/reports?page=2');
    let rows = 0;
    const print = vi.spyOn(window, 'print').mockImplementation(() => {
      rows = page.querySelectorAll('tbody tr').length;
    });
    answer = of({
      ...sales,
      rows: { ...sales.rows, items: [...sales.rows.items, ...sales.rows.items], totalPages: 1 },
      keys: [...sales.keys, ...sales.keys],
    });
    buttonOf('Print').click();
    await vi.waitFor(() => expect(print).toHaveBeenCalledOnce());

    expect(get).toHaveBeenLastCalledWith(['admin', 'reports', 'sales'], {
      language: 'en',
      page: 1,
      pageSize: 1000,
    });
    expect(rows).toBe(4);
    window.dispatchEvent(new Event('afterprint'));
    await harness.fixture.whenStable();
    expect(page.querySelectorAll('tbody tr')).toHaveLength(2);
  });

  it('sends reports that are too long for paper to Excel', async () => {
    answer = of({ ...sales, rows: { ...sales.rows, totalCount: 1001 } });
    await open();
    const print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
    buttonOf('Print').click();

    expect(print).not.toHaveBeenCalled();
    expect(shownToasts().at(-1)).toContain('at most 1,000 rows');
  });

  it('explains which days are possible', async () => {
    await open();
    await choose('2024-01-01', '2025-01-01');
    expect(textOf(page.querySelector('.period-error'))).toContain('at most 366 days');
    await choose('1999-12-31', '2000-01-01');
    expect(textOf(page.querySelector('.period-error'))).toContain('2000');
    expect(TestBed.inject(Router).url).toBe('/admin/reports');

    await choose('2024-01-01', '2024-12-31');
    expect(textOf(page.querySelector('.period-error'))).toBe('');
    expect(TestBed.inject(Router).url).toContain('from=2024-01-01&to=2024-12-31');
  });

  it('ignores an address that makes no sense', async () => {
    await open('/admin/reports?type=x&from=2020-01-01&to=2026-01-01&page=-3');

    expect(get).toHaveBeenLastCalledWith(['admin', 'reports', 'sales'], {
      language: 'en',
      page: 1,
    });
  });

  it('has no days for the stock', async () => {
    answer = of({ ...sales, from: null, to: null, sales: null });
    await open('/admin/reports?type=inventory');

    expect(page.querySelector('form')).toBeNull();
    expect(textOf(page.querySelector('.header [role="status"]'))).toBe('Rows: 30');
  });

  it('downloads the file once for the days that are shown', async () => {
    const file = new Subject<DownloadedFile>();
    download.mockReturnValue(file);
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:report');
    const saved: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement,
    ) {
      saved.push(this.download);
    });
    await open('/admin/reports?from=2027-01-01&to=2027-01-30');

    const button = buttonOf('Download Excel');
    button.click();
    button.click();
    expect(download).toHaveBeenCalledExactlyOnceWith(['admin', 'reports', 'sales', 'excel'], {
      from: '2027-01-01',
      to: '2027-01-30',
      language: 'en',
    });
    file.next({ content: new Blob(['x']), name: 'sales.xlsx' });
    file.complete();
    await harness.fixture.whenStable();
    expect(saved).toEqual(['sales.xlsx']);
  });

  it('explains why there is no file', async () => {
    download.mockReturnValue(throwError(() => new ApiError(403, 'forbidden')));
    await open();

    buttonOf('Download Excel').click();
    await harness.fixture.whenStable();
    expect(shownToasts().at(-1)).toBe("You don't have permission to do this.");
  });

  it('says when a report is empty or fails', async () => {
    answer = of({ ...sales, rows: { items: [], page: 1, totalCount: 0, totalPages: 0 } });
    await open();
    expect(page.querySelector('table')).toBeNull();
    expect(textOf(page)).toContain('There is nothing in this report.');

    answer = throwError(() => new ApiError(0, 'network_error'));
    await TestBed.inject(Router).navigateByUrl('/admin/reports?type=orders');
    await harness.fixture.whenStable();
    expect(page.querySelector('app-load-error')).not.toBeNull();
  });
});
