import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from './app.routes';
import { ApiService } from './core/api/services/api.service';
import { I18nService } from './core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from './core/i18n/services/translated-title-strategy';

const api = {
  provide: ApiService,
  useValue: { get: () => of({ name: 'NexaCart API', version: '1.2.3' }) },
};

describe('routes', () => {
  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        api,
        { provide: TitleStrategy, useExisting: TranslatedTitleStrategy },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<HTMLElement> {
    const harness = await RouterTestingHarness.create(url);
    await harness.fixture.whenStable();
    return harness.fixture.nativeElement as HTMLElement;
  }

  it('shows the storefront layout around the home page', async () => {
    const page = await open('/');

    expect(page.querySelector('app-storefront-layout app-home')).not.toBeNull();
    expect(TestBed.inject(Title).getTitle()).toBe('NexaCart');
  });

  it('opens the dashboard inside the admin layout', async () => {
    const page = await open('/admin');

    expect(page.querySelector('app-admin-layout h1')?.textContent).toBe('Dashboard');
    expect(page.querySelector('.sidebar [aria-current="page"]')?.textContent).toContain(
      'Dashboard',
    );
    expect(page.querySelector('app-api-status')?.textContent).toContain('1.2.3');
    expect(TestBed.inject(Title).getTitle()).toBe('Dashboard · NexaCart');
  });

  it('has a page behind every link in both layouts', async () => {
    const links = [...(await open('/')).querySelectorAll('a')].map((a) => a.getAttribute('href')!);
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideRouter(routes, withComponentInputBinding()), api],
    });
    const harness = await RouterTestingHarness.create('/admin');
    const root = harness.fixture.nativeElement as HTMLElement;
    links.push(...[...root.querySelectorAll('a')].map((a) => a.getAttribute('href')!));

    for (const link of new Set(links)) {
      await harness.navigateByUrl(link);
      expect(root.querySelector('app-not-found'), link).toBeNull();
    }
  });

  it('shows the not found page for an unknown address', async () => {
    expect((await open('/nope')).querySelector('app-not-found')).not.toBeNull();
  });
});
