import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { Product } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import {
  InventoryItem,
  StockActivity,
  StockChange,
} from '../../../core/inventory/inventory.models';
import { brand, category } from '../../../testing/catalog';
import { controlOf, shownActions, shownToasts } from '../../../testing/controls';
import { loginAs, productManager } from '../../../testing/users';

const all: readonly Permission[] = [
  'dashboard.read',
  'products.read',
  'products.update',
  'inventory.read',
  'inventory.adjust',
  'orders.read',
];
const size = (value: string) => ({
  attributeId: '1',
  name: 'Size',
  nameAr: null,
  value,
  valueAr: null,
});
const variant = (id: string, value: string, isActive = true) => ({
  id,
  sku: `BOOT-${value}`,
  price: 1870,
  compareAtPrice: null,
  isActive,
  attributes: [size(value)],
});

const boot: Product = {
  id: '5',
  name: 'Boot',
  nameAr: null,
  slug: 'boot',
  description: 'With laces',
  descriptionAr: null,
  metaTitle: null,
  metaDescription: null,
  brand: brand('6', 'Volt'),
  categories: [category('2', 'Boots')],
  isActive: true,
  isPublished: true,
  variants: [variant('41', '41'), variant('42', '42', false)],
  images: [],
  rating: 4.5,
  reviewCount: 2,
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: null,
  version: 'v1',
};

const item = (variantId: string, onHand: number, reserved: number): InventoryItem => ({
  variantId,
  sku: `BOOT-${variantId}`,
  product: boot,
  image: null,
  attributes: [size(variantId)],
  isActive: variantId === '41',
  onHand,
  reserved,
  available: onHand - reserved,
  lowStockThreshold: 5,
  status: 'InStock',
});

const activity: StockActivity = {
  from: '2026-12-30',
  to: '2026-12-31',
  changes: [{ variantId: '41', day: '2026-12-31', added: 10, removed: 3, shipped: 2 }],
};

const change = (id: number, changes: Partial<StockChange> = {}): StockChange => ({
  id,
  variantId: '41',
  sku: 'BOOT-41',
  product: boot,
  type: 'StockReceived',
  onHandChange: 10,
  reservedChange: 0,
  onHandAfter: 12,
  reservedAfter: 0,
  orderId: null,
  orderNumber: null,
  reason: null,
  userName: 'Sara Ali',
  createdAt: '2026-12-30T10:00:00Z',
  ...changes,
});
const reserved = change(8, {
  type: 'OrderReservation',
  onHandChange: 0,
  reservedChange: 2,
  onHandAfter: 20,
  reservedAfter: 3,
  orderId: '77',
  orderNumber: '261231-000077',
  createdAt: '2026-12-31T10:00:00Z',
});
const removed = change(7, {
  type: 'StockAdjustmentDecrease',
  onHandChange: -1,
  onHandAfter: 11,
  reason: 'Damaged',
  userName: null,
});

const listOf = (items: readonly unknown[], page = 1, totalPages = 1) => ({
  items,
  page,
  totalPages,
  totalCount: items.length,
});

type Call = (
  path: readonly (string | number)[],
  body?: Record<string, unknown>,
) => Observable<unknown>;

describe('details of a product', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let permissions: readonly Permission[];
  let history: (query: Record<string, unknown>) => unknown;
  let answers: Record<string, unknown>;
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const patch = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    permissions = all;
    history = () => listOf([reserved, removed, change(6)]);
    answers = {
      'admin/products/5': boot,
      'admin/inventory': listOf([item('41', 20, 3), item('42', 4, 0)]),
      'admin/inventory/products/5/activity': activity,
    };
    get.mockReset().mockImplementation((path, query) => {
      const name = path.join('/');
      return of(name === 'admin/inventory/transactions' ? history(query!) : answers[name]);
    });
    post
      .mockReset()
      .mockImplementation((path) =>
        of(path[0] === 'auth' ? loginAs({ ...productManager, permissions }) : item('41', 25, 3)),
      );
    patch.mockReset().mockImplementation((_, body) => of({ ...boot, ...body }));

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, patch } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url = '/admin/products/5'): Promise<void> {
    await TestBed.inject(SessionService).login({ email: 'a@example.com', password: 'Passw0rd1' });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  async function press(text: string): Promise<void> {
    [...page.querySelectorAll<HTMLElement>('main :is(button, p-togglebutton)')]
      .find((button) => button.textContent.trim() === text || button.ariaLabel === text)!
      .click();
    await settle();
  }

  const clean = (element: Element | null) => element?.textContent.replace(/\s+/g, ' ').trim();
  const textsOf = (selector: string) => [...page.querySelectorAll(selector)].map(clean);
  /** Added, removed and on hand, of every day. */
  const chartNumbers = () =>
    [...page.querySelectorAll('app-stock-chart tbody tr')].map((row) =>
      [...row.querySelectorAll('td')].map(clean),
    );
  const asked = (name: string) =>
    get.mock.calls.filter(([path]) => path.join('/') === name).map(([, query]) => query);
  const askedForChanges = () => asked('admin/inventory/transactions').at(-1);

  it('shows what there is of a product, and what happened to it', async () => {
    await open();

    expect(clean(page.querySelector('h1'))).toBe('Boot');
    // What isn't sold any more is still there, but can't be sold.
    expect(textsOf('.tiles dt')).toEqual([
      'Can be sold',
      'On hand',
      'Reserved',
      'Left with orders',
    ]);
    expect(textsOf('.tiles strong')).toEqual(['17', '24', '3', '2']);
    expect(page.querySelector('a[href="/products/boot"]')).not.toBeNull();
    expect(textsOf('.variants .name')).toEqual(['41', '42']);

    expect(askedForChanges()).toEqual({
      productId: '5',
      variantId: undefined,
      kind: undefined,
      page: 1,
      pageSize: 10,
    });
    expect(textsOf('.movement .name')).toEqual([
      'Reserved for an order',
      'Correction: remove',
      'New stock arrived',
    ]);
    expect(textsOf('.amount')).toEqual([
      '2Can be sold: 19 to 17',
      '−1On hand: 12 to 11',
      '+10On hand: 2 to 12',
    ]);
    expect(page.querySelector('.movement a')!.getAttribute('href')).toBe('/admin/orders/77');
    expect(textsOf('.reason')).toEqual(['Damaged']);
    expect(textsOf('.movement')[1]).toContain('The system');
    // One day for the last two.
    expect(textsOf('.above .day')).toHaveLength(2);
  });

  it('works the chart back from the stock, also of one variant', async () => {
    await open();
    expect(chartNumbers()).toEqual([
      ['0', '0', '17'],
      ['10', '3', '24'],
    ]);

    await press('42');
    expect(TestBed.inject(Router).url).toBe('/admin/products/5?variantId=42');
    expect(askedForChanges()).toMatchObject({ variantId: '42', page: 1 });
    expect(chartNumbers().map((numbers) => numbers.at(-1))).toEqual(['4', '4']);
  });

  it('filters by what happened, and keeps that in the address', async () => {
    await open('/admin/products/5?kind=Removed&variantId=41');
    expect(askedForChanges()).toMatchObject({ kind: 'Removed', variantId: '41' });

    history = () => listOf([]);
    await press('Reserved');
    expect(TestBed.inject(Router).url).toBe('/admin/products/5?kind=Reserved&variantId=41');
    expect(clean(page.querySelector('app-empty-state'))).toContain('No changes match');

    await press('All changes');
    expect(TestBed.inject(Router).url).toBe('/admin/products/5?variantId=41');
  });

  it('ignores filters that do not exist', async () => {
    await open('/admin/products/5?kind=Nothing&variantId=99');
    expect(askedForChanges()).toMatchObject({ kind: undefined, variantId: undefined });
  });

  it('adds older movements below, and goes on reading there', async () => {
    history = ({ page }) =>
      page === 1
        ? listOf([change(9), change(8)], 1, 2)
        : // Something happened in between, so one of them moved to this page.
          listOf([change(8), change(7)], 2, 2);
    await open();
    await press('Show older movements');

    expect([...page.querySelectorAll('.movement')].map(({ id }) => id)).toEqual([
      'movement-9',
      'movement-8',
      'movement-7',
    ]);
    expect(document.activeElement?.id).toBe('movement-7');
    expect(page.textContent).not.toContain('Show older movements');

    await press('Added');
    expect(page.querySelectorAll('.movement')).toHaveLength(2);
  });

  it('can try again when the movements do not arrive', async () => {
    const answer = get.getMockImplementation()!;
    get.mockImplementation((path, query) =>
      path.includes('transactions')
        ? throwError(() => new ApiError(500, 'unexpected'))
        : answer(path, query),
    );
    await open();
    expect(page.querySelector('app-stock-movements app-load-error')).not.toBeNull();

    get.mockImplementation(answer);
    page.querySelector<HTMLElement>('app-stock-movements app-load-error button')!.click();
    await settle();
    expect(page.querySelectorAll('.movement')).toHaveLength(3);
  });

  it('hides the product from the store, and takes it back', async () => {
    await open();
    await press('Hide from the store');

    expect(clean(page.querySelector('.title p-tag'))).toBe('Hidden');
    expect(page.querySelector('a[href="/products/boot"]')).toBeNull();
    expect(shownToasts()).toEqual(['Boot is now hidden from the store.']);

    shownActions().at(-1)!();
    await settle();
    expect(clean(page.querySelector('.title p-tag'))).toBe('Published');
  });

  it('shows the new numbers after changing the stock', async () => {
    await open();
    page.querySelector<HTMLElement>('.variants button')!.click();
    await settle();
    const dialog = await vi.waitFor(() => {
      const found = document.querySelector<HTMLElement>('[role="dialog"]');
      expect(found).not.toBeNull();
      return found!;
    });
    const quantity = controlOf(dialog, 'quantity')!;
    quantity.value = '5';
    quantity.dispatchEvent(new Event('input'));
    answers['admin/inventory'] = listOf([item('41', 25, 3), item('42', 4, 0)]);
    dialog.querySelector('form')!.dispatchEvent(new Event('submit'));

    await vi.waitFor(() => expect(textsOf('.tiles strong')[0]).toBe('22'));
    expect(asked('admin/inventory/transactions')).toHaveLength(2);
    expect(asked('admin/inventory/products/5/activity')).toHaveLength(2);
  });

  it('only shows and offers what the employee may see and do', async () => {
    permissions = ['dashboard.read', 'products.read'];
    await open();

    expect(textsOf('.variants .name')).toEqual(['41', '42']);
    expect(page.querySelector('app-stock-movements')).toBeNull();
    expect(page.querySelector('.tiles')).toBeNull();
    expect(page.querySelector('.header .buttons')).toBeNull();
    expect(asked('admin/inventory')).toEqual([]);
  });
});
