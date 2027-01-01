import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { customer, loginAs, productManager } from '../../testing/users';

const refuse = (status: number, code: string) => throwError(() => new ApiError(status, code));

describe('account pages', () => {
  let page: HTMLElement;
  let harness: RouterTestingHarness;
  const post = vi.fn<(path: readonly string[], body?: unknown) => Observable<unknown>>();

  beforeEach(async () => {
    localStorage.clear();
    post.mockReset().mockReturnValue(of(undefined));
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          // The pages around the ones under test only say that there is no connection.
          useValue: { post, get: () => refuse(0, 'network_error') },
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

  function fill(name: string, value: string): void {
    const input = page.querySelector<HTMLInputElement>(`main input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }

  async function submit(): Promise<void> {
    page.querySelector('main form')!.dispatchEvent(new Event('submit'));
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const url = () => TestBed.inject(Router).url;
  const errorOf = (name: string) => page.querySelector(`#${name}-error`)?.textContent;

  it('returns to the page that asked to sign in', async () => {
    post.mockReturnValue(of(loginAs(customer)));
    await open('/account/wishlist');
    expect(url()).toBe('/login?returnUrl=%2Faccount%2Fwishlist');

    fill('email', customer.email);
    fill('password', 'Passw0rd1');
    await submit();

    expect(url()).toBe('/account/wishlist');
  });

  it('takes employees to the admin area', async () => {
    post.mockReturnValue(of(loginAs(productManager)));
    await open('/login');

    fill('email', productManager.email);
    fill('password', 'Passw0rd1');
    await submit();

    expect(url()).toBe('/admin/dashboard');
  });

  it('explains a failed sign-in and keeps the form', async () => {
    post.mockReturnValue(refuse(401, 'invalid_credentials'));
    await open('/login');

    fill('email', customer.email);
    fill('password', 'wrong');
    await submit();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('incorrect');
    expect(url()).toBe('/login');
  });

  it('shows what is missing, moves the focus there, and sends nothing', async () => {
    await open('/register');
    document.body.append(page);
    fill('fullName', 'Sara Ali');
    fill('email', 'not-an-email');
    fill('phoneNumber', '0221234567');
    fill('password', 'onlyletters');
    await submit();

    expect(errorOf('fullName')).toBeUndefined();
    expect(errorOf('email')).toContain('full email');
    expect(errorOf('phoneNumber')).toContain('Egyptian');
    expect(errorOf('password')).toContain('one number');
    const email = page.querySelector<HTMLInputElement>('#email')!;
    expect(document.activeElement).toBe(email);
    expect(email.getAttribute('aria-invalid')).toBe('true');
    expect(email.getAttribute('aria-describedby')).toBe('email-error');
    expect(post).not.toHaveBeenCalled();
  });

  it('ticks what a new password has, and shows it on request', async () => {
    await open('/register');
    const rules = () =>
      [...page.querySelectorAll('#password-rules li')].map((rule) => rule.matches('.met'));
    const password = page.querySelector<HTMLInputElement>('#password')!;
    expect(rules()).toEqual([false, false]);
    expect(password.type).toBe('password');
    expect(password.getAttribute('aria-describedby')).toBe('password-rules');
    expect(password.autocomplete).toBe('new-password');

    fill('password', 'longenough');
    page.querySelector<HTMLElement>('app-password-field button')!.click();
    await harness.fixture.whenStable();
    expect(rules()).toEqual([true, false]);
    expect(password.type).toBe('text');
  });

  it('registers in the current language, then signs in', async () => {
    post.mockImplementation((path) => of(path[1] === 'login' ? loginAs(customer) : undefined));
    await open('/register');
    await fillRegistration();

    const paths = post.mock.calls.map(([path]) => path.join('/'));
    expect(paths).toEqual(['auth/register', 'auth/login', 'cart/merge']);
    expect(post.mock.calls[0][1]).toMatchObject({ language: 'en', phoneNumber: '01012345678' });
    expect(url()).toBe('/');
  });

  it('says on the field that the email is taken, until it changes', async () => {
    post.mockReturnValue(refuse(409, 'email_taken'));
    await open('/register');
    await fillRegistration();

    expect(errorOf('email')).toContain('already has an account');
    expect(page.querySelector('[role="alert"]')).toBeNull();

    fill('email', 'other@example.com');
    await harness.fixture.whenStable();
    expect(errorOf('email')).toBeUndefined();
  });

  it('sends the values of the reset link, and removes them from the address', async () => {
    await open('/reset-password#userId=6f9619ff-8b86-4d01-b42d-00cf4fc964f6&token=abc_-1');
    expect(TestBed.inject(Location).path(true)).toBe('/reset-password');

    fill('newPassword', 'N3w-password');
    await submit();

    expect(post).toHaveBeenCalledWith(['auth', 'reset-password'], {
      userId: '6f9619ff-8b86-4d01-b42d-00cf4fc964f6',
      token: 'abc_-1',
      newPassword: 'N3w-password',
    });
    expect(page.querySelector('main [role="status"]')?.textContent).toContain('was saved');
  });

  it.each(['/reset-password', '/verify-email#userId=x&token=abc'])(
    'explains an incomplete link: %s',
    async (link) => {
      await open(link);

      expect(page.querySelector('[role="alert"]')?.textContent).toContain("isn't valid");
      expect(post).not.toHaveBeenCalled();
    },
  );

  it('confirms the email as soon as the link opens', async () => {
    await open('/verify-email#userId=6f9619ff-8b86-4d01-b42d-00cf4fc964f6&token=abc');

    expect(post).toHaveBeenCalledWith(['auth', 'verify-email'], {
      userId: '6f9619ff-8b86-4d01-b42d-00cf4fc964f6',
      token: 'abc',
    });
    expect(page.querySelector('main [role="status"]')?.textContent).toContain('confirmed');
  });

  async function fillRegistration(): Promise<void> {
    fill('fullName', 'Sara Ali');
    fill('email', customer.email);
    fill('phoneNumber', '01012345678');
    fill('password', 'Passw0rd1');
    await submit();
  }
});
