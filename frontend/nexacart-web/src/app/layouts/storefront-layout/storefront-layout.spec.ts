import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiService } from '../../core/api/services/api.service';
import { SessionService } from '../../core/auth/services/session.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { customer, loginAs } from '../../testing/users';

const CATEGORIES = [
  {
    id: 1,
    slug: 'fashion',
    name: 'Fashion',
    nameAr: 'أزياء',
    image: null,
    children: [{ id: 2, slug: 'men', name: 'Men', nameAr: null, image: null, children: [] }],
  },
];

describe('StorefrontLayout', () => {
  let page: HTMLElement;
  let harness: RouterTestingHarness;
  let calls: string[];

  beforeEach(async () => {
    localStorage.clear();
    calls = [];
    const answers: Record<string, unknown> = {
      categories: CATEGORIES,
      cart: { items: [], itemCount: 0, subtotal: 0, canCheckout: false, coupon: null },
      'wishlist/ids': [4, 5],
      products: { items: [], page: 1, totalCount: 0, totalPages: 0 },
      wishlist: { items: [], page: 1, totalCount: 0, totalPages: 0 },
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get: (path: readonly string[]) => {
              calls.push(path.join('/'));
              return of(answers[path.join('/')] ?? []);
            },
            post: () => of(loginAs(customer)),
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await harness.fixture.whenStable();
  }

  const menuButton = () => page.querySelector<HTMLButtonElement>('app-category-menu button')!;
  const panel = () => page.querySelector<HTMLElement>('#category-menu');
  const drawer = () => document.querySelector<HTMLElement>('.p-drawer');
  const current = (area: string) =>
    [...page.querySelectorAll(`${area} [aria-current="page"]`)].map((a) => a.textContent.trim());

  async function openMenu(): Promise<void> {
    menuButton().click();
    await harness.fixture.whenStable();
  }

  it('shows the categories, and the ones below them, when asked', async () => {
    await open('/cart');
    expect(calls).not.toContain('categories');
    expect(menuButton().getAttribute('aria-expanded')).toBe('false');

    await openMenu();

    expect(menuButton().getAttribute('aria-expanded')).toBe('true');
    const links = [...panel()!.querySelectorAll('a')].map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/categories/fashion', '/categories/men', '/categories']);
    expect(panel()!.getAttribute('role')).toBe('group');
  });

  it('closes the categories after a choice', async () => {
    await open('/cart');
    await openMenu();

    panel()!.querySelector<HTMLElement>('a[href="/categories/men"]')!.click();

    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/categories/men'));
    await vi.waitFor(() => expect(panel()).toBeNull());
  });

  it('closes the categories with Escape, and goes back to the button', async () => {
    await open('/cart');
    await openMenu();
    const link = panel()!.querySelector('a')!;
    link.focus();

    link.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    await vi.waitFor(() => expect(panel()).toBeNull());
    expect(document.activeElement).toBe(menuButton());
  });

  it('tells the offers from the other products', async () => {
    await open('/products?onSale=true');
    expect(current('header')).toEqual(['Offers']);

    await harness.navigateByUrl('/products');
    await harness.fixture.whenStable();
    expect(current('header')).toEqual(['Products']);

    await harness.navigateByUrl('/cart');
    await harness.fixture.whenStable();
    expect(current('header')).toEqual([]);
    expect(current('app-bottom-bar')).toEqual(['Cart']);
  });

  it('counts the saved products', async () => {
    await open('/cart');
    const heart = () => page.querySelector('header a[href="/account/wishlist"]')!;
    expect(heart().getAttribute('aria-label')).toBe('Wishlist');

    await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
    await harness.fixture.whenStable();

    expect(heart().getAttribute('aria-label')).toBe('Wishlist, products: 2');
    expect(heart().querySelector('.count')?.textContent).toBe('2');
  });

  it('opens the drawer as a dialog, and closes it after a choice', async () => {
    await open('/cart');
    const opener = page.querySelector<HTMLButtonElement>('.menu-button')!;
    opener.focus();
    opener.click();
    await harness.fixture.whenStable();

    expect(drawer()?.getAttribute('role')).toBe('dialog');
    expect(drawer()?.getAttribute('aria-label')).toBe('Main navigation');

    drawer()!.querySelector<HTMLElement>('a[href="/categories/fashion"]')!.click();

    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/categories/fashion'));
    await vi.waitFor(() => expect(drawer()).toBeNull());
  });
});
