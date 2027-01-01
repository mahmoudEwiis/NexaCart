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
import { InventoryItem, StockChange } from '../../../core/inventory/inventory.models';
import { loginAs, productManager } from '../../../testing/users';
import { controlOf, shownToasts } from '../../../testing/controls';

const product = { id: 5, name: 'Shirt', nameAr: 'قميص' };
const shirt: InventoryItem = {
  variantId: 11,
  sku: 'SHIRT-M',
  product,
  image: null,
  attributes: [{ attributeId: 1, name: 'Size', nameAr: null, value: 'M', valueAr: 'وسط' }],
  isActive: true,
  onHand: 6,
  reserved: 4,
  available: 2,
  lowStockThreshold: 5,
  status: 'LowStock',
};
const mug: InventoryItem = {
  ...shirt,
  variantId: 12,
  sku: 'MUG',
  attributes: [],
  isActive: false,
  onHand: 0,
  reserved: 0,
  available: 0,
  status: 'OutOfStock',
};

const change = (id: number, changes: Partial<StockChange>): StockChange => ({
  id,
  variantId: 11,
  sku: 'SHIRT-M',
  product,
  type: 'StockReceived',
  onHandChange: 10,
  reservedChange: 0,
  onHandAfter: 10,
  reservedAfter: 0,
  orderId: null,
  reason: null,
  userName: 'Sara Ali',
  createdAt: '2026-12-31T10:00:00Z',
  ...changes,
});

const listOf = (items: readonly unknown[]) => ({
  items,
  page: 1,
  totalPages: 1,
  totalCount: items.length,
});

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('inventory', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  let permissions: readonly Permission[];
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    permissions = ['dashboard.read', 'inventory.read', 'inventory.adjust'];
    answers = {
      'admin/inventory': listOf([shirt, mug]),
      'admin/inventory/low-stock': listOf([mug, shirt]),
      'admin/inventory/transactions': listOf([
        change(2, {
          type: 'OrderDeduction',
          onHandChange: -2,
          reservedChange: -2,
          onHandAfter: 8,
          orderId: 31,
          userName: null,
        }),
        change(1, { reason: 'Delivery 7' }),
      ]),
    };
    get.mockReset().mockImplementation((path) => of(answers[path.join('/')]));
    post
      .mockReset()
      .mockImplementation((path) =>
        of(
          path[0] === 'auth'
            ? loginAs({ ...productManager, permissions })
            : { ...shirt, onHand: 9, available: 5 },
        ),
      );
    put.mockReset().mockReturnValue(of({ ...shirt, lowStockThreshold: 1 }));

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
        { provide: ApiService, useValue: { get, post, put } },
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

  const url = () => TestBed.inject(Router).url;
  const textOf = (element: Element | null | undefined) =>
    element?.textContent.replace(/\s+/g, ' ').trim() ?? null;
  const rows = () => [...page.querySelectorAll('.row')].map(textOf);
  const field = (name: string) => controlOf<HTMLInputElement>(page, name)!;
  const errorOf = (name: string) => textOf(page.querySelector(`#${name}-error`));
  const adjustments = () => post.mock.calls.filter(([path]) => path[0] === 'admin');
  const isOpen = () => page.querySelector('dialog[open]') !== null;
  /** Without the count in the menu, which asks for a single item. */
  const loads = (path: string) =>
    get.mock.calls.filter(
      ([p, query]) => p.join('/') === path && !(query as { pageSize?: number })?.pageSize,
    ).length;

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event(field(name).tagName === 'SELECT' ? 'change' : 'input'));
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

  describe('stock', () => {
    it('shows the quantities of every variant', async () => {
      await open('/admin/inventory');

      expect(rows()[0]).toContain('Shirt · MSHIRT-MRunning outCan be sold: 2On hand: 6Reserved: 4');
      expect(rows()[1]).toContain('Out of stockNot for sale');
      expect(page.querySelector('.row a')?.getAttribute('href')).toBe(
        '/admin/inventory/history?variantId=11',
      );
    });

    it('is found by the filters in the address', async () => {
      await open('/admin/inventory?search=shirt&status=LowStock&page=2');
      expect(get).toHaveBeenCalledWith(['admin', 'inventory'], {
        search: 'shirt',
        status: 'LowStock',
        page: 2,
      });
      expect(field('status').value).toBe('LowStock');

      fill('search', ' mug ');
      fill('status', '');
      await submit('search form');
      expect(url()).toBe('/admin/inventory?search=mug');
    });

    it('has a list of what is running out', async () => {
      await open('/admin/inventory');
      await press('To restock');

      expect(url()).toBe('/admin/inventory?view=low');
      expect(get).toHaveBeenLastCalledWith(['admin', 'inventory', 'low-stock'], { page: 1 });
      expect(rows()[0]).toContain('MUG');
      expect(page.querySelector('search')).toBeNull();
      expect(textOf(page.querySelector('.views [aria-current="page"]'))).toBe('To restock');
    });

    it('can only be changed with the permission', async () => {
      permissions = ['dashboard.read', 'inventory.read'];
      await open('/admin/inventory');

      expect(page.querySelectorAll('.row button')).toHaveLength(0);
      expect(page.querySelectorAll('.row a')).toHaveLength(2);
    });
  });

  describe('changing the stock', () => {
    it('adds new stock without a reason, and shows the result', async () => {
      await open('/admin/inventory');
      await press('Change the stock');
      fill('quantity', '3');
      await submit('app-adjustment-dialog form');

      expect(adjustments()).toEqual([
        [
          ['admin', 'inventory', 'adjustments'],
          { variantId: 11, type: 'StockReceived', quantity: 3, reason: null },
        ],
      ]);
      expect(isOpen()).toBe(false);
      expect(shownToasts()).toEqual(['Saved. SHIRT-M: 5 can be sold now.']);
      expect(loads('admin/inventory')).toBe(2);
    });

    it('needs a reason for a correction', async () => {
      await open('/admin/inventory');
      await press('Change the stock');
      fill('quantity', '1.5');
      fill('type', 'StockAdjustmentDecrease');
      await submit('app-adjustment-dialog form');

      expect(errorOf('quantity')).toBe('Enter a whole number from 1 to 100000.');
      expect(errorOf('reason')).toBe('Fill in this field.');
      expect(adjustments()).toHaveLength(0);

      fill('type', 'StockReceived');
      await settle();
      expect(errorOf('reason')).toBeNull();
    });

    it('explains that reserved stock can not be removed', async () => {
      await open('/admin/inventory');
      await press('Change the stock');
      post.mockReturnValue(throwError(() => new ApiError(409, 'insufficient_stock')));
      fill('type', 'StockAdjustmentDecrease');
      fill('quantity', '5');
      fill('reason', ' Damaged ');
      await submit('app-adjustment-dialog form');

      expect(adjustments()[0][1]).toMatchObject({ quantity: 5, reason: 'Damaged' });
      expect(errorOf('quantity')).toContain("There aren't that many");
      expect(isOpen()).toBe(true);

      // Nothing was saved, so there is nothing to load again.
      await press('Cancel');
      expect(loads('admin/inventory')).toBe(1);

      // The next one starts empty.
      await press('Change the stock');
      expect(field('quantity').value).toBe('');
      expect(field('type').value).toBe('StockReceived');
      expect(errorOf('quantity')).toBeNull();
    });

    it('sets when to warn', async () => {
      await open('/admin/inventory?view=low');
      page.querySelectorAll<HTMLElement>('.row')[1].querySelectorAll('button')[1].click();
      await settle();
      expect(field('threshold').value).toBe('5');

      fill('threshold', '-1');
      await submit('app-threshold-dialog form');
      expect(errorOf('threshold')).toBe('Enter a whole number from 0 to 100000.');

      fill('threshold', '1');
      await submit('app-threshold-dialog form');
      expect(put).toHaveBeenCalledWith(['admin', 'inventory', 11, 'low-stock-threshold'], {
        threshold: 1,
      });
      expect(loads('admin/inventory/low-stock')).toBe(2);
      // The row may be gone now.
      expect(document.activeElement?.tagName).toBe('H1');
    });
  });

  describe('history', () => {
    it('says what changed, why and by whom', async () => {
      await open('/admin/inventory/history');

      expect(rows()[0]).toMatch(/^Shipped with an orderShirt · SHIRT-M.*The system · Order 31/);
      expect(rows()[0]).toContain('On hand: −2 (now 8)Reserved: −2 (now 0)');
      expect(rows()[1]).toContain('Reason: Delivery 7');
      expect(rows()[1]).toContain('Sara Ali');
      expect(rows()[1]).toMatch(/On hand: \+10 \(now 10\)$/);
    });

    it('is found by variant, kind and days', async () => {
      await open(
        '/admin/inventory/history?variantId=11&type=StockReceived&from=2026-12-03&to=2026-12-31',
      );

      expect(get).toHaveBeenLastCalledWith(['admin', 'inventory', 'transactions'], {
        variantId: 11,
        type: 'StockReceived',
        fromDate: new Date(2026, 11, 3).toISOString(),
        // The last day counts too.
        toDate: new Date(2027, 0, 1).toISOString(),
        page: 1,
      });
      expect(textOf(page.querySelector('app-stock-history'))).toContain(
        'Only the changes of Shirt · SHIRT-M',
      );

      fill('type', '');
      fill('from', '');
      await submit('search form');
      expect(url()).toBe('/admin/inventory/history?variantId=11&to=2026-12-31');

      await press('Clear');
      expect(url()).toBe('/admin/inventory/history');
    });

    it('ignores what makes no sense in the address', async () => {
      await open('/admin/inventory/history?variantId=x&type=Magic&from=2026-12-31&to=2026-12-01');

      expect(get).toHaveBeenLastCalledWith(['admin', 'inventory', 'transactions'], {
        variantId: undefined,
        type: undefined,
        fromDate: new Date(2026, 11, 1).toISOString(),
        toDate: new Date(2027, 0, 1).toISOString(),
        page: 1,
      });
    });
  });
});
