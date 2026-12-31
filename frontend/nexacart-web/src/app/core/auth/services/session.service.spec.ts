import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { customer, loginAs } from '../../../testing/users';
import { apiErrorInterceptor } from '../../api/interceptors/api-error.interceptor';
import { ApiService } from '../../api/services/api.service';
import { authInterceptor } from '../interceptors/auth.interceptor';
import { SessionService } from './session.service';

const LOGIN = '/api/v1/auth/login';
const RENEW = '/api/v1/auth/refresh-token';
const PROFILE = '/api/v1/auth/me';

describe('SessionService', () => {
  let session: SessionService;
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiErrorInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    session = TestBed.inject(SessionService);
    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const ok = (data: unknown) => ({ success: true, message: '', data });

  /** Lets promises that are already settled continue. */
  const settle = () => new Promise((resolve) => setTimeout(resolve));

  async function signIn(): Promise<void> {
    const login = session.login({ email: customer.email, password: 'Passw0rd1' });
    http.expectOne(LOGIN).flush(ok(loginAs(customer)));
    await login;
  }

  const expire = (url: string) =>
    http
      .expectOne(url)
      .flush({ code: 'unauthorized' }, { status: 401, statusText: 'Unauthorized' });

  it('sends the access token after signing in, and only to our API', async () => {
    await signIn();

    api.get(['auth', 'me']).subscribe();
    TestBed.inject(HttpClient).get('https://example.com/').subscribe();

    expect(http.expectOne(PROFILE).request.headers.get('Authorization')).toBe('Bearer token-1');
    expect(http.expectOne('https://example.com/').request.headers.has('Authorization')).toBe(false);
    expect(session.user()).toEqual(customer);
  });

  it('never stores the token', async () => {
    await signIn();

    expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('token-1');
  });

  it('renews an expired token once for all the requests that need it', async () => {
    await signIn();
    const results = Promise.all([
      firstValueFrom(api.get(['auth', 'me'])),
      firstValueFrom(api.get(['auth', 'sessions'])),
    ]);

    expire(PROFILE);
    expire('/api/v1/auth/sessions');
    await settle();
    http.expectOne(RENEW).flush(ok(loginAs(customer, 'token-2')));
    await settle();

    const retried = http.expectOne(PROFILE);
    expect(retried.request.headers.get('Authorization')).toBe('Bearer token-2');
    retried.flush(ok('me'));
    http.expectOne('/api/v1/auth/sessions').flush(ok('sessions'));
    expect(await results).toEqual(['me', 'sessions']);
  });

  it('signs out when the session is over', async () => {
    await signIn();
    const result = firstValueFrom(api.get(['auth', 'me']));

    expire(PROFILE);
    await settle();
    http
      .expectOne(RENEW)
      .flush({ code: 'session_ended' }, { status: 401, statusText: 'Unauthorized' });

    await expect(result).rejects.toMatchObject({ code: 'unauthorized' });
    expect(session.user()).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('stays signed in when the server cannot be reached', async () => {
    await signIn();
    const result = firstValueFrom(api.get(['auth', 'me']));

    expire(PROFILE);
    await settle();
    http.expectOne(RENEW).error(new ProgressEvent('error'));

    await expect(result).rejects.toMatchObject({ code: 'network_error' });
    expect(session.user()).toEqual(customer);
  });

  it('tries again when another tab renewed at the same moment', async () => {
    await signIn();
    const renewed = session.renew();
    await settle();

    http
      .expectOne(RENEW)
      .flush({ code: 'refresh_in_progress' }, { status: 409, statusText: 'Conflict' });
    await new Promise((resolve) => setTimeout(resolve, 600));
    http.expectOne(RENEW).flush(ok(loginAs(customer, 'token-2')));

    expect(await renewed).toBe(true);
  });

  it('asks for the earlier session once, and never for guests', async () => {
    await session.restore();
    http.expectNone(RENEW);

    localStorage.setItem('signed-in-user', '7');
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiErrorInterceptor, authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    session = TestBed.inject(SessionService);
    http = TestBed.inject(HttpTestingController);
    const restored = Promise.all([session.restore(), session.restore()]);
    await settle();
    http.expectOne(RENEW).flush(ok(loginAs(customer)));
    await restored;

    expect(session.user()).toEqual(customer);
  });

  it('forgets the user on logout even when the server cannot be reached', async () => {
    await signIn();

    const logout = session.logout();
    await settle();
    http.expectOne('/api/v1/auth/logout').error(new ProgressEvent('error'));
    await logout;

    expect(session.user()).toBeNull();
    expect(session.accessToken).toBeNull();
  });

  it('follows a sign-out in another tab', async () => {
    await signIn();

    window.dispatchEvent(new StorageEvent('storage', { key: 'signed-in-user', newValue: null }));

    expect(session.user()).toBeNull();
  });
});
