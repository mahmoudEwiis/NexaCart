import { AxeBuilder } from '@axe-core/playwright';
import { Page } from '@playwright/test';
import { Customer, Employee, expect, test, uniqueName } from './store';

const RULES = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'];

/** How the store looks: the language also decides the direction. */
const LOOKS = [
  {
    name: 'English on a computer',
    language: 'en',
    size: { width: 1280, height: 800 },
    drawer: null,
    account: 'My account',
    delete: 'Delete',
  },
  {
    name: 'Arabic on a phone',
    language: 'ar',
    size: { width: 375, height: 812 },
    // Only small screens have it.
    drawer: 'فتح القائمة',
    account: 'حسابي',
    delete: 'حذف',
  },
];

/** Opens pages, and collects what is wrong with them, so one run shows everything. */
class Inspector {
  private readonly problems: string[] = [];
  private path = '';

  constructor(private readonly page: Page) {
    page.on('console', (message) => {
      // A refused script or style, among others.
      if (message.type() === 'error') {
        this.problems.push(`${this.path}: ${message.text()}`);
      }
    });
  }

  async use(look: (typeof LOOKS)[number]): Promise<void> {
    await this.page.setViewportSize(look.size);
    await this.page.evaluate((value) => localStorage.setItem('language', value), look.language);
  }

  async visit(paths: readonly string[]): Promise<void> {
    for (const path of paths) {
      this.path = path;
      await this.page.goto(path);
      await expect(this.page.getByRole('heading', { level: 1 })).toBeVisible();
      await this.page.waitForLoadState('networkidle');
      await this.check();
    }
  }

  private async check(ignored: string[] = []): Promise<void> {
    const { violations } = await new AxeBuilder({ page: this.page })
      .withTags(RULES)
      .disableRules(ignored)
      .analyze();
    for (const { id, help, nodes } of violations) {
      const places = nodes.map((node) => node.target.join(' ')).slice(0, 3);
      this.problems.push(`${this.path}: ${id} (${help}) at ${places.join(' | ')}`);
    }

    const overflow = await this.page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    if (overflow > 0) {
      this.problems.push(`${this.path}: scrolls sideways by ${overflow} pixels`);
    }
  }

  /** Checks what a button opens, and closes it with the keyboard. */
  async open(path: string, button: string, role: 'dialog' | 'menu'): Promise<void> {
    this.path = `${path} (${button})`;
    await this.page.goto(path);
    await this.page.getByRole('button', { name: button }).first().click();
    const opened = this.page.getByRole(role);
    await expect(opened).toBeVisible();
    // While it fades in, its colors are not the real ones.
    await this.page.evaluate(() =>
      Promise.allSettled(document.getAnimations().map((animation) => animation.finished)),
    );
    // A menu opens at the end of the page, outside of its regions, but gets the focus.
    await this.check(role === 'menu' ? ['region'] : []);
    await this.page.keyboard.press('Escape');
    await expect(opened).toBeHidden();
  }

  finish(): void {
    expect(this.problems).toEqual([]);
  }
}

/** The number at the end of the address. */
function idOf(page: Page): string {
  return /(\d+)$/.exec(new URL(page.url()).pathname)![1];
}

async function deliverOrder(customer: Customer, employee: Employee) {
  const product = await employee.addProduct();
  await customer.addToCart(product, 2);
  await customer.page.getByRole('link', { name: 'Checkout' }).click();
  const number = await customer.placeOrder();
  await employee.openOrder(number);
  await employee.do('Confirm the order');
  await employee.do('Start preparing');
  await employee.do('Ship the order', { 'Who delivers it': 'Fast Delivery' });
  await employee.do('Mark as delivered');
  return { product, orderId: idOf(employee.page) };
}

for (const look of LOOKS) {
  test(`everybody can use the store: ${look.name}`, async ({ customer, employee }) => {
    test.setTimeout(120_000);
    const { page } = customer;
    const { product, orderId } = await deliverOrder(customer, employee);
    await customer.addToCart(product, 1);
    const slug = await employee.slugOf(product);

    const inspector = new Inspector(page);
    await inspector.use(look);
    await inspector.visit([
      '/',
      '/products',
      `/products?search=${encodeURIComponent(product.name)}`,
      `/products/${slug}`,
      '/categories',
      '/cart',
      '/checkout',
      '/account/profile',
      '/account/orders',
      `/account/orders/${orderId}`,
      `/account/orders/${orderId}/return`,
      `/account/orders/${orderId}/invoice`,
      '/account/notifications',
      '/account/wishlist',
      '/account/security',
      '/account/addresses',
      '/account/addresses/new',
      '/nothing-here',
    ]);
    await inspector.open('/', look.account, 'menu');
    if (look.drawer) {
      await inspector.open('/', look.drawer, 'dialog');
    }
    inspector.finish();
  });

  test(`everybody can sign in: ${look.name}`, async ({ page }) => {
    await page.goto('/');
    const inspector = new Inspector(page);
    await inspector.use(look);
    await inspector.visit(['/login', '/register', '/forgot-password', '/reset-password']);
    inspector.finish();
  });

  test(`everybody can run the store: ${look.name}`, async ({ customer, employee }) => {
    test.setTimeout(120_000);
    const { page, api } = employee;
    const { product, orderId } = await deliverOrder(customer, employee);
    const category = await api.send<{ id: number }>('POST', 'admin/categories', {
      name: `Category ${uniqueName()}`,
    });
    const brand = await api.send<{ id: number }>('POST', 'admin/brands', {
      name: `Brand ${uniqueName()}`,
    });

    const inspector = new Inspector(page);
    await inspector.use(look);
    await inspector.visit([
      '/admin/dashboard',
      '/admin/products',
      '/admin/products/new',
      `/admin/products/${product.id}`,
      '/admin/products/attributes',
      '/admin/categories',
      `/admin/categories/${category.id}`,
      '/admin/brands',
      `/admin/brands/${brand.id}`,
      '/admin/inventory',
      '/admin/inventory/history',
      '/admin/orders',
      `/admin/orders/${orderId}`,
      `/admin/orders/${orderId}/invoice`,
      '/admin/returns',
      '/admin/customers',
      '/admin/coupons',
      '/admin/coupons/new',
      '/admin/reviews',
      '/admin/reports',
      '/admin/users',
      '/admin/users/new',
      '/admin/roles',
      '/admin/roles/new',
      '/admin/settings',
      '/admin/settings/shipping',
    ]);
    await inspector.open('/admin/brands', look.delete, 'dialog');
    if (look.drawer) {
      await inspector.open('/admin/brands', look.drawer, 'dialog');
    }
    inspector.finish();
  });
}
