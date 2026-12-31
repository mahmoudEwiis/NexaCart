import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router, TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from './app.routes';
import { ApiService } from './core/api/services/api.service';
import { User } from './core/auth/models/auth.models';
import { SessionService } from './core/auth/services/session.service';
import { I18nService } from './core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from './core/i18n/services/translated-title-strategy';
import { customer, loginAs, productManager } from './testing/users';

/** Every list is empty. */
function answerTo(path: string): unknown {
  switch (path) {
    case 'status':
      return { name: 'NexaCart API', version: '1.2.3' };
    case 'cart':
      return { items: [], itemCount: 0, subtotal: 0, canCheckout: false, coupon: null };
    case 'products':
    case 'wishlist':
    case 'notifications':
    case 'admin/products':
      return { items: [], page: 1, totalCount: 0, totalPages: 0 };
    default:
      return [];
  }
}

describe('routes', () => {
  let user: User;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get: (path: readonly string[]) => of(answerTo(path.join('/'))),
            post: () => of(loginAs(user)),
          },
        },
        { provide: TitleStrategy, useExisting: TranslatedTitleStrategy },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function signIn(as: User): Promise<void> {
    user = as;
    await TestBed.inject(SessionService).login({ email: as.email, password: 'Passw0rd1' });
  }

  async function open(url: string): Promise<{ page: HTMLElement; harness: RouterTestingHarness }> {
    const harness = await RouterTestingHarness.create(url);
    await harness.fixture.whenStable();
    return { page: harness.fixture.nativeElement as HTMLElement, harness };
  }

  const url = () => TestBed.inject(Router).url;

  it('shows the storefront layout around the home page', async () => {
    const { page } = await open('/');

    expect(page.querySelector('app-storefront-layout app-home')).not.toBeNull();
    expect(TestBed.inject(Title).getTitle()).toBe('NexaCart');
  });

  it('opens the dashboard inside the admin layout', async () => {
    await signIn(productManager);
    const { page } = await open('/admin');

    expect(page.querySelector('app-admin-layout h1')?.textContent).toBe('Dashboard');
    expect(page.querySelector('.sidebar [aria-current="page"]')?.textContent).toContain(
      'Dashboard',
    );
    expect(page.querySelector('app-api-status')?.textContent).toContain('1.2.3');
    expect(TestBed.inject(Title).getTitle()).toBe('Dashboard · NexaCart');
  });

  it('asks guests to sign in before the admin area', async () => {
    await open('/admin/products');

    expect(url()).toBe('/login?returnUrl=%2Fadmin%2Fproducts');
  });

  it('keeps customers out of the admin area', async () => {
    await signIn(customer);
    const { page } = await open('/admin/products');

    expect(page.querySelector('app-forbidden')).not.toBeNull();
    expect(page.querySelector('app-admin-layout')).toBeNull();
  });

  it('shows employees only the pages they can open', async () => {
    await signIn(productManager);
    const { page, harness } = await open('/admin');

    const links = [...page.querySelectorAll('.sidebar nav a')].map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/admin/dashboard', '/admin/products', '/admin/categories']);

    await harness.navigateByUrl('/admin/orders');
    expect(page.querySelector('app-forbidden')).not.toBeNull();
  });

  it('leaves a protected page when the user signs out', async () => {
    await signIn(customer);
    await open('/account/profile');
    expect(url()).toBe('/account/profile');

    await TestBed.inject(SessionService).logout();

    await vi.waitFor(() => expect(url()).toBe('/login?returnUrl=%2Faccount%2Fprofile'));
  });

  it('has a page behind every link in both layouts', async () => {
    await signIn(productManager);
    const { page, harness } = await open('/');
    const hrefs = () => [...page.querySelectorAll('a')].map((a) => a.getAttribute('href')!);
    const links = hrefs();
    await harness.navigateByUrl('/admin');
    links.push(...hrefs());

    for (const link of new Set(links)) {
      await harness.navigateByUrl(link);
      expect(page.querySelector('app-not-found, app-forbidden'), link).toBeNull();
    }
  });

  it('shows the not found page for an unknown address', async () => {
    const { page } = await open('/nope');

    expect(page.querySelector('app-not-found')).not.toBeNull();
  });
});
