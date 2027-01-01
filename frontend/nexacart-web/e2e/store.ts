import { APIRequestContext, Browser, Page, test as base, expect } from '@playwright/test';
import { EMPLOYEE } from './settings';

const CAIRO = 1;
export const DELIVERY = 60;
export const PRICE = 250;

export interface Product {
  readonly id: string;
  readonly name: string;
  /** The one of size M. Size S has no stock. */
  readonly variantId: string;
}

interface Credentials {
  readonly email: string;
  readonly password: string;
}

/** The steps that are not what a test is about go straight to the API. */
class Api {
  private constructor(
    private readonly request: APIRequestContext,
    private readonly token: string,
  ) {}

  static async signIn(request: APIRequestContext, user: Credentials): Promise<Api> {
    const { accessToken } = await answerOf<{ accessToken: string }>(
      request.post('/api/v1/auth/login', { data: user }),
    );
    return new Api(request, accessToken);
  }

  send<T>(method: string, path: string, data?: unknown): Promise<T> {
    return answerOf<T>(
      this.request.fetch(`/api/v1/${path}`, {
        method,
        data,
        headers: { Authorization: `Bearer ${this.token}` },
      }),
    );
  }
}

async function answerOf<T>(sent: ReturnType<APIRequestContext['fetch']>): Promise<T> {
  const response = await sent;
  const body = await response.text();
  expect(response.ok(), `${response.url()} answered ${response.status()}: ${body}`).toBe(true);
  return (JSON.parse(body) as { data: T }).data;
}

/** The numbers of one size: in the store, and promised to orders. */
interface Stock {
  readonly onHand: number;
  readonly reserved: number;
}

/** Somebody who runs the store, in a browser of their own. */
export class Employee {
  constructor(
    readonly page: Page,
    readonly api: Api,
  ) {}

  /** Adds a product with 5 pieces of size M, that no other test knows. */
  async addProduct(): Promise<Product> {
    const name = `Shirt ${uniqueName()}`;
    const size = await this.api.send<{ id: string }>('POST', 'admin/product-attributes', {
      name: `Size ${uniqueName()}`,
    });
    const product = await this.api.send<{ id: string; variants: { id: string }[] }>(
      'POST',
      'admin/products',
      {
        name,
        variants: ['S', 'M'].map((value) => ({
          sku: `${uniqueName()}-${value}`,
          price: PRICE,
          attributes: [{ attributeId: size.id, value }],
        })),
      },
    );
    await this.api.send('PATCH', `admin/products/${product.id}/status`, { isPublished: true });
    const variantId = product.variants[1].id;
    await this.api.send('POST', 'admin/inventory/adjustments', {
      variantId,
      type: 'StockReceived',
      quantity: 5,
    });
    return { id: product.id, name, variantId };
  }

  /** Invites somebody who hasn't chosen a password yet. */
  async invite(roleName: string): Promise<{ id: string; fullName: string; email: string }> {
    const roles = await this.api.send<{ id: string; name: string }[]>('GET', 'admin/roles');
    const email = `${uniqueName().toLowerCase()}@example.com`;
    const fullName = `Omar ${uniqueName()}`;
    const { employee } = await this.api.send<{ employee: { id: string } }>('POST', 'admin/users', {
      fullName,
      email,
      phoneNumber: '01212345678',
      language: 'en',
      roleIds: [roles.find(({ name }) => name === roleName)!.id],
    });
    return { id: employee.id, fullName, email };
  }

  async slugOf({ id }: Product): Promise<string> {
    return (await this.api.send<{ slug: string }>('GET', `products/${id}`)).slug;
  }

  async stockOf({ name, variantId }: Product): Promise<Stock> {
    const { items } = await this.api.send<{ items: (Stock & { variantId: string })[] }>(
      'GET',
      `admin/inventory?search=${encodeURIComponent(name)}`,
    );
    const { onHand, reserved } = items.find((item) => item.variantId === variantId)!;
    return { onHand, reserved };
  }

  async openOrder(number: string): Promise<void> {
    await this.page.goto('/admin/orders');
    await this.page.getByLabel('Order, name or phone').fill(number);
    await this.page.getByRole('button', { name: 'Search', exact: true }).click();
    await this.page.getByRole('link', { name: number }).click();
    await expect(this.page.getByRole('heading', { level: 1 })).toContainText(number);
  }

  /** Presses a button of the order, and answers the question that follows. */
  async do(action: string, answers: Readonly<Record<string, string>> = {}): Promise<void> {
    await this.page.getByRole('button', { name: action }).click();
    const dialog = this.page.getByRole('dialog');
    for (const [label, text] of Object.entries(answers)) {
      await dialog.getByLabel(label).fill(text);
    }
    await dialog.getByRole('button', { name: action }).click();
    await expect(dialog).toBeHidden();
    await expect(this.page.getByRole('alert').getByText('Saved.').last()).toBeVisible();
  }
}

/** Somebody with an account and an address, but nothing in the cart. */
export class Customer {
  constructor(
    readonly page: Page,
    readonly api?: Api,
  ) {}

  async addToCart(product: Product, quantity: number): Promise<void> {
    await this.page.goto('/');
    await this.page.getByRole('searchbox', { name: 'Search the store' }).fill(product.name);
    await this.page.keyboard.press('Enter');
    await this.page.getByRole('link', { name: product.name }).first().click();
    await expect(this.page.getByRole('heading', { level: 1 })).toHaveText(product.name);
    await this.page.getByRole('button', { name: 'M', exact: true }).click();
    const field = this.page.getByRole('spinbutton', { name: 'Quantity' });
    await field.press('Control+a');
    await field.pressSequentially(String(quantity));
    await field.press('Tab');
    await expect(field).toHaveValue(String(quantity));
    await this.page.getByRole('button', { name: 'Add to cart' }).click();
    await this.page.getByRole('link', { name: 'View the cart' }).click();
  }

  /** Wants to give one piece of the first product back. */
  async askForReturn(orderId: string): Promise<void> {
    const { items } = await this.api!.send<{ items: { id: string }[] }>('GET', `orders/${orderId}`);
    await this.api!.send('POST', 'returns', {
      orderId,
      reason: 'ChangedMind',
      items: [{ orderItemId: items[0].id, quantity: 1 }],
    });
  }

  /** Says something about a product that was delivered. */
  async review(product: Product, rating: number, comment: string): Promise<void> {
    await this.api!.send('POST', `products/${product.id}/reviews`, { rating, comment });
  }

  /** Orders what is in the cart, and returns the number of the order. */
  async placeOrder(): Promise<string> {
    await this.page.getByRole('radio', { name: /Cash on delivery/ }).check();
    await this.page.getByRole('button', { name: 'Place order' }).click();
    await expect(
      this.page.getByRole('heading', { name: 'Thank you for your order' }),
    ).toBeVisible();
    const text = await this.page.getByRole('main').innerText();
    return /\d{6}-\d{6}/.exec(text)![0];
  }
}

/** The id at the end of the address. */
function idOf(page: Page): string {
  return /([\da-f-]{36})$/.exec(new URL(page.url()).pathname)![1];
}

/** Two pieces, paid with cash that the store doesn't have yet. */
export async function deliverOrder(customer: Customer, employee: Employee) {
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

/** A name that no other test uses, also when a test runs again. */
export function uniqueName(): string {
  return crypto.randomUUID().slice(0, 8).toUpperCase();
}

export function newAccount() {
  return {
    fullName: 'Sara Ali',
    email: `${uniqueName().toLowerCase()}@example.com`,
    phoneNumber: '01012345678',
    password: 'Passw0rd1',
  };
}

/** A browser of its own, signed in through the form. */
async function signIn(browser: Browser, user: Credentials): Promise<Page> {
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.goto('/login');
  await page.getByLabel('Email').fill(user.email);
  await page.getByRole('textbox', { name: 'Password' }).fill(user.password);
  await page.getByRole('main').getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'My account' })).toBeVisible();
  return page;
}

/** The content policy stops code without telling the user, so a test has to look for it. Returns what it stopped. */
function watchPolicy(page: Page): string[] {
  const blocked: string[] = [];
  page.on('console', (message) => {
    if (/Content Security Policy|TrustedHTML/.test(message.text())) {
      blocked.push(message.text());
    }
  });
  return blocked;
}

export const test = base.extend<{ employee: Employee; customer: Customer }>({
  page: async ({ page }, use) => {
    const blocked = watchPolicy(page);
    await use(page);
    expect(blocked).toEqual([]);
  },

  employee: async ({ browser, request }, use) => {
    const api = await Api.signIn(request, EMPLOYEE);
    await api.send('PUT', 'admin/shipping-rates', {
      rates: [{ governorateId: CAIRO, price: DELIVERY }],
    });
    const page = await signIn(browser, EMPLOYEE);
    const blocked = watchPolicy(page);
    await use(new Employee(page, api));
    expect(blocked).toEqual([]);
    await page.context().close();
  },

  customer: async ({ browser, request }, use) => {
    const account = newAccount();
    await answerOf(request.post('/api/v1/auth/register', { data: account }));
    const api = await Api.signIn(request, account);
    await api.send('POST', 'addresses', {
      recipientName: account.fullName,
      phoneNumber: account.phoneNumber,
      governorateId: CAIRO,
      city: 'Nasr City',
      street: 'Makram Ebeid',
      buildingNumber: '12',
    });
    const page = await signIn(browser, account);
    const blocked = watchPolicy(page);
    await use(new Customer(page, api));
    expect(blocked).toEqual([]);
    await page.context().close();
  },
});

export { expect };
