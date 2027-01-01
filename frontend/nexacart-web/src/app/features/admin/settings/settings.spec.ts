import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ShippingRate, StoreSettings } from '../../../core/settings/settings.models';
import { loginAs, productManager } from '../../../testing/users';
import { answerQuestion, shownToasts } from '../../../testing/controls';

const settings: StoreSettings = {
  taxRate: 14,
  freeShippingThreshold: null,
  paymentWindowMinutes: 30,
  returnWindowDays: 14,
};
const rate = (id: number, nameEn: string, price: number | null): ShippingRate => ({
  governorate: { id, nameEn, nameAr: nameEn },
  price,
});
const rates = [rate(1, 'Cairo', 50), rate(2, 'Giza', null), rate(4, 'Qalyubia', 55)];

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('settings', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  const put = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    put.mockReset();

    const answers: Record<string, unknown> = {
      'admin/settings': settings,
      'admin/shipping-rates': rates,
    };
    const user = {
      ...productManager,
      permissions: ['dashboard.read', 'settings.manage'] as const,
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        {
          provide: ApiService,
          useValue: {
            get: (path: readonly string[]) => of(answers[path.join('/')]),
            post: () => of(loginAs(user)),
            put,
          },
        },
      ],
    });
    await TestBed.inject(I18nService).select('en');
    await TestBed.inject(SessionService).login({ email: user.email, password: 'Passw0rd1' });
  });

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const field = (name: string) => page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
  const errorOf = (name: string) => page.querySelector(`[id="${name}-error"]`)?.textContent ?? null;
  const priceValues = () =>
    [0, 1, 2].map(
      (index) =>
        page.querySelector(`input[name="rates.${index}.price"]`) &&
        field(`rates.${index}.price`).value,
    );
  const bar = () => page.querySelector('.bar');
  const buttonOf = (text: string) =>
    [...page.querySelectorAll('button')].find((button) => button.textContent.includes(text))!;
  async function press(element: HTMLElement): Promise<void> {
    element.click();
    await settle();
  }

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
  }

  async function submit(name: string): Promise<void> {
    field(name).form!.dispatchEvent(new Event('submit'));
    await settle();
  }

  it('shows and saves the general settings', async () => {
    put.mockImplementation((_path, body) => of(body));
    await open('/admin/settings');
    expect(field('taxRate').value).toBe('14');
    expect(field('freeShippingThreshold').value).toBe('');

    fill('taxRate', '12.5');
    fill('freeShippingThreshold', '1500');
    await submit('taxRate');

    expect(put).toHaveBeenCalledWith(['admin', 'settings'], {
      taxRate: 12.5,
      freeShippingThreshold: 1500,
      paymentWindowMinutes: 30,
      returnWindowDays: 14,
    });
    expect(shownToasts()).toEqual(['Saved.']);
  });

  it('explains values that can not be right', async () => {
    await open('/admin/settings');
    fill('taxRate', '101');
    fill('freeShippingThreshold', '0');
    fill('paymentWindowMinutes', '4');
    fill('returnWindowDays', '');
    await submit('taxRate');

    expect(put).not.toHaveBeenCalled();
    expect(errorOf('taxRate')).toContain('from 0 to 100');
    expect(errorOf('freeShippingThreshold')).toContain('above 0');
    expect(errorOf('paymentWindowMinutes')).toContain('from 5 to 1440');
    expect(errorOf('returnWindowDays')).toContain('Fill in');
  });

  it('asks before unsaved changes are lost', async () => {
    await open('/admin/settings');
    fill('taxRate', '10');

    const url = () => TestBed.inject(Router).url;
    const leave = () => TestBed.inject(Router).navigateByUrl('/admin/settings/shipping');
    const staying = leave();
    // The navigation waits for the answer.
    await answerQuestion(false);
    await staying;
    expect(url()).toBe('/admin/settings');

    const leaving = leave();
    await answerQuestion(true);
    await leaving;
    expect(url()).toBe('/admin/settings/shipping');
  });

  it('opens a governorate with the price of its zone, and saves only what changed', async () => {
    put.mockReturnValue(of([rates[0], rate(2, 'Giza', 50), rates[2]]));
    await open('/admin/settings/shipping');
    expect(page.querySelector('main')?.textContent).toContain('You deliver to 2 of 3');
    expect(page.querySelector('.zone h3')?.textContent).toBe('Greater Cairo');
    expect(priceValues()).toEqual(['50', null, '55']);
    expect(page.querySelectorAll('.rate')[1].textContent).toContain('No delivery');
    expect(bar()).toBeNull();

    await press(field('rates.1.delivered'));
    expect(priceValues()).toEqual(['50', '50', '55']);
    expect(page.querySelector('form [role="status"]')?.textContent).toContain('Unsaved changes: 1');
    await submit('rates.1.price');

    expect(put).toHaveBeenCalledExactlyOnceWith(['admin', 'shipping-rates'], {
      rates: [{ governorateId: 2, price: 50 }],
    });
    expect(page.querySelector('main')?.textContent).toContain('You deliver to 3 of 3');
    expect(bar()).toBeNull();
    expect(document.activeElement?.id).toBe('shipping-heading');
    expect(shownToasts()).toEqual(['Saved.']);
  });

  it('gives a zone one price, but leaves closed governorates closed', async () => {
    await open('/admin/settings/shipping');
    fill('rates.0.price', '65.5');
    await settle();
    await press(buttonOf('One price for the zone'));

    expect(priceValues()).toEqual(['65.5', null, '65.5']);
    expect(bar()?.textContent).toContain('Unsaved changes: 2');
  });

  it('forgets changes', async () => {
    await open('/admin/settings/shipping');
    fill('rates.0.price', '0');
    await press(field('rates.2.delivered'));
    expect(priceValues()).toEqual(['0', null, null]);

    await press(buttonOf('Discard'));
    expect(priceValues()).toEqual(['50', null, '55']);
    expect(bar()).toBeNull();
    expect(put).not.toHaveBeenCalled();
    expect(await TestBed.inject(Router).navigateByUrl('/admin/settings')).toBe(true);
  });

  it('counts only what differs from what is saved', async () => {
    await open('/admin/settings/shipping');
    fill('rates.0.price', '50.00');
    await settle();
    expect(bar()).toBeNull();

    // Closed and opened again, it still has its price.
    await press(field('rates.0.delivered'));
    expect(bar()).not.toBeNull();
    await press(field('rates.0.delivered'));
    expect(bar()).toBeNull();
  });

  it('stops the delivery to a governorate', async () => {
    put.mockReturnValue(of(rates.map((item) => ({ ...item, price: null }))));
    await open('/admin/settings/shipping');
    await press(field('rates.0.delivered'));
    await press(field('rates.2.delivered'));
    await press(buttonOf('Save the prices'));

    expect(put.mock.calls[0][1]).toEqual({
      rates: [
        { governorateId: 1, price: null },
        { governorateId: 4, price: null },
      ],
    });
    expect(page.querySelector('main p-message')?.textContent).toContain("don't deliver anywhere");
  });

  it('needs a price where the store delivers', async () => {
    await open('/admin/settings/shipping');
    fill('rates.2.price', '');
    await submit('rates.2.price');

    expect(put).not.toHaveBeenCalled();
    expect(errorOf('rates.2.price')).toContain('Fill in');
    expect(document.activeElement).toBe(field('rates.2.price'));
  });

  it('shows on the field which price the server refused', async () => {
    put.mockReturnValue(
      throwError(
        () =>
          new ApiError(400, 'validation_failed', [
            // The first one that was sent, which is the last one on the page.
            { field: 'rates[0].price', code: 'shipping_price', message: '' },
          ]),
      ),
    );
    await open('/admin/settings/shipping');
    fill('rates.2.price', '70');
    await submit('rates.2.price');

    expect(errorOf('rates.2.price')).toContain('from 0 to 10000');
    expect(document.activeElement).toBe(field('rates.2.price'));
  });
});
