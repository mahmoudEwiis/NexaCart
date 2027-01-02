import { AxeBuilder } from '@axe-core/playwright';
import { Page } from '@playwright/test';
import { deliverOrder, expect, test, uniqueName } from './store';

const RULES = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa', 'best-practice'];

/** How the store looks: the language also decides the direction. */
const LOOKS = [
  {
    name: 'English on a computer',
    language: 'en',
    size: { width: 1280, height: 800 },
    drawer: null,
    // Only large screens have it.
    categories: 'Categories',
    account: 'My account',
    delete: 'Delete',
    status: 'Status',
    adjust: 'Change the stock',
    cash: 'Record the cash',
    calendar: 'open the calendar',
    more: 'More actions',
    changeRoles: 'Change the roles',
  },
  {
    name: 'Arabic on a phone',
    language: 'ar',
    size: { width: 375, height: 812 },
    // Only small screens have it.
    drawer: 'فتح القائمة',
    categories: null,
    account: 'حسابي',
    delete: 'حذف',
    status: 'الحالة',
    adjust: 'تعديل الكمية',
    cash: 'تسجيل التحصيل',
    calendar: 'فتح التقويم',
    more: 'إجراءات أخرى',
    changeRoles: 'تغيير الأدوار',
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
    // The bar at the bottom of phones covers a part of what is there until the page scrolls,
    // and axe would call that part too small to touch.
    await this.page.evaluate(() => {
      document
        .querySelector<HTMLElement>('app-bottom-bar')
        ?.style.setProperty('position', 'static');
    });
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
  async open(
    path: string,
    button: string,
    role: 'dialog' | 'alertdialog' | 'menu' | 'group',
  ): Promise<void> {
    this.path = `${path} (${button})`;
    await this.page.goto(path);
    await this.page.getByRole('button', { name: button }).first().click();
    // The categories are a group with the name of their button.
    const opened = this.page.getByRole(role, role === 'group' ? { name: button } : {});
    await expect(opened).toBeVisible();
    await this.settle();
    // A menu opens at the end of the page, outside of its regions, but gets the focus.
    await this.check(role === 'menu' ? ['region'] : []);
    await this.page.keyboard.press('Escape');
    await expect(opened).toBeHidden();
  }

  /** Checks the dialog of an action that is in the menu of a row. */
  async openFromMenu(path: string, menu: string, action: string): Promise<void> {
    this.path = `${path} (${action})`;
    await this.page.goto(path);
    await this.page.getByRole('button', { name: menu }).first().click();
    await expect(this.page.getByRole('menu')).toBeFocused();
    await this.page.getByRole('menuitem', { name: action }).click();
    await expect(this.page.getByRole('dialog')).toBeVisible();
    await this.settle();
    await this.check();
    await this.page.keyboard.press('Escape');
    await expect(this.page.getByRole('dialog')).toBeHidden();
  }

  /** Checks the page after something was switched, with the bar that offers to save it. */
  async switch(path: string): Promise<void> {
    this.path = `${path} (changed)`;
    await this.page.goto(path);
    await this.page.getByRole('switch').first().click();
    await expect(this.page.locator('.bar')).toBeVisible();
    await this.settle();
    await this.check();
    await this.page.locator('.bar button').first().click();
    await expect(this.page.locator('.bar')).toBeHidden();
  }

  /** Checks the list of choices of a field. */
  async openChoices(path: string, label: string): Promise<void> {
    this.path = `${path} (${label})`;
    await this.page.goto(path);
    await this.page.getByRole('combobox', { name: label }).click();
    await expect(this.page.getByRole('listbox')).toBeVisible();
    await this.settle();
    await this.check();
    await this.page.keyboard.press('Escape');
    await expect(this.page.getByRole('listbox')).toBeHidden();
  }

  /** Deletes an item of a list, and checks the message about it. */
  async delete(path: string, name: string, button: string): Promise<void> {
    this.path = `${path} (message)`;
    await this.page.goto(path);
    const item = this.page.getByRole('row').filter({ hasText: name });
    await item.getByRole('button', { name: button }).click();
    await this.page.getByRole('alertdialog').getByRole('button', { name: button }).click();
    await expect(this.page.getByRole('alert')).toBeVisible();
    await expect(this.page.getByRole('alertdialog')).toBeHidden();
    await this.settle();
    await this.check(['region']);
  }

  /** While something fades in, its colors are not the real ones. */
  private async settle(): Promise<void> {
    await this.page.evaluate(() =>
      Promise.allSettled(
        document
          .getAnimations()
          // Those that follow the scrolling never finish.
          .filter(({ timeline }) => timeline === document.timeline)
          .map((animation) => animation.finished),
      ),
    );
  }

  finish(): void {
    expect(this.problems).toEqual([]);
  }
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
      `/products?search=${encodeURIComponent(product.name)}&inStock=true&minPrice=1`,
      `/products/${slug}`,
      `/products/${slug}#reviews`,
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
    if (look.categories) {
      await inspector.open('/', look.categories, 'group');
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
    // Opens about 50 pages and dialogs.
    test.setTimeout(240_000);
    const { page, api } = employee;
    const { product, orderId } = await deliverOrder(customer, employee);
    await customer.askForReturn(orderId);
    await customer.review(product, 4, 'Soft and light');
    const category = await api.send<{ id: string }>('POST', 'admin/categories', {
      name: `Category ${uniqueName()}`,
    });
    const coupon = await api.send<{ id: string }>('POST', 'admin/coupons', {
      code: `SALE-${uniqueName()}`,
      discountType: 'FreeShipping',
      startsAt: '2026-01-01T00:00:00Z',
      productIds: [product.id],
      categoryIds: [category.id],
      isActive: true,
    });
    const { customer: buyer } = await api.send<{ customer: { id: string } }>(
      'GET',
      `admin/orders/${orderId}`,
    );
    const role = await api.send<{ id: string }>('POST', 'admin/roles', {
      name: `Role ${uniqueName()}`,
      permissions: ['orders.read'],
    });
    const [builtIn] = await api.send<{ id: string }[]>('GET', 'admin/roles');
    const invited = await employee.invite('OrderManager');
    const me = await api.send<{ id: string }>('GET', 'auth/me');
    const brandName = `Brand ${uniqueName()}`;
    const brand = await api.send<{ id: string }>('POST', 'admin/brands', {
      name: brandName,
    });

    const inspector = new Inspector(page);
    await inspector.use(look);
    await inspector.visit([
      '/admin/dashboard',
      '/admin/products',
      '/admin/products/new',
      `/admin/products/${product.id}`,
      `/admin/products/${product.id}/edit`,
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
      `/admin/customers/${buyer.id}`,
      '/admin/coupons',
      '/admin/coupons/new',
      `/admin/coupons/${coupon.id}`,
      `/admin/coupons/${coupon.id}/usages`,
      '/admin/reviews',
      '/admin/reports',
      '/admin/reports?type=orders',
      '/admin/reports?type=inventory',
      '/admin/users',
      '/admin/users/new',
      `/admin/users/${invited.id}`,
      `/admin/users/${me.id}/activity`,
      '/admin/roles',
      '/admin/roles/new',
      `/admin/roles/${role.id}`,
      // Of super admins, which nobody can change.
      `/admin/roles/${builtIn.id}`,
      '/admin/settings',
      '/admin/settings/shipping',
    ]);
    // The page stands beside the menu, not below it.
    await page.goto('/admin/brands');
    const heading = await page.getByRole('heading', { level: 1 }).boundingBox();
    expect(heading!.y).toBeLessThan(200);

    await inspector.open('/admin/brands', look.delete, 'alertdialog');
    await inspector.open('/admin/inventory', look.adjust, 'dialog');
    await inspector.open(`/admin/orders/${orderId}`, look.cash, 'dialog');
    await inspector.open('/admin/orders', look.calendar, 'dialog');
    await inspector.open('/admin/coupons/new', look.calendar, 'dialog');
    await inspector.open('/admin/coupons', look.more, 'menu');
    await inspector.open('/admin/orders', look.more, 'menu');
    await inspector.open('/admin/returns', look.more, 'menu');
    await inspector.open('/admin/customers', look.more, 'menu');
    await inspector.open('/admin/reviews', look.more, 'menu');
    await inspector.open('/admin/users', look.more, 'menu');
    await inspector.openFromMenu('/admin/users?status=invited', look.more, look.changeRoles);
    await inspector.open('/admin/roles', look.more, 'menu');
    await inspector.switch('/admin/settings/shipping');
    await inspector.openChoices('/admin/products', look.status);
    await inspector.delete('/admin/brands', brandName, look.delete);
    if (look.drawer) {
      await inspector.open('/admin/brands', look.drawer, 'dialog');
    }
    inspector.finish();
  });
}
