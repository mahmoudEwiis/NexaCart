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
const rates = [rate(1, 'Cairo', 50), rate(2, 'Giza', null), rate(3, 'Alexandria', null)];

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('settings', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  const put = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    put.mockReset();

    // The test browser has no modal dialogs.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
    HTMLDialogElement.prototype.close = function (value?: string) {
      this.returnValue = value ?? '';
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };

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
  const priceValues = () => [0, 1, 2].map((index) => field(`rates.${index}.price`).value);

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
    expect(page.querySelector('main .success')?.textContent).toContain('Saved.');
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
    const dialog = () => page.querySelector<HTMLDialogElement>('app-confirm-dialog dialog')!;
    // The navigation waits for the answer, so the page isn't stable until then.
    const question = () => new Promise((resolve) => setTimeout(resolve));
    const staying = leave();
    await question();
    expect(dialog().open).toBe(true);
    dialog().close('');
    await staying;
    expect(url()).toBe('/admin/settings');

    const leaving = leave();
    await question();
    dialog().close('confirmed');
    await leaving;
    expect(url()).toBe('/admin/settings/shipping');
  });

  it('fills the empty prices, and saves all of them together', async () => {
    put.mockReturnValue(of([rates[0], rate(2, 'Giza', 0), rate(3, 'Alexandria', 75.5)]));
    await open('/admin/settings/shipping');
    expect(page.querySelector('main')?.textContent).toContain('You deliver to 1 of 3');
    expect(page.querySelector('label[for="rates.0.price"]')?.textContent).toBe('Cairo');
    expect(priceValues()).toEqual(['50', '', '']);

    fill('rates.1.price', '0');
    fill('fillPrice', '75.5');
    await submit('fillPrice');
    expect(priceValues()).toEqual(['50', '0', '75.5']);
    expect(put).not.toHaveBeenCalled();

    await submit('rates.0.price');
    expect(put).toHaveBeenCalledWith(['admin', 'shipping-rates'], {
      rates: [
        { governorateId: 1, price: 50 },
        { governorateId: 2, price: 0 },
        { governorateId: 3, price: 75.5 },
      ],
    });
    expect(page.querySelector('main')?.textContent).toContain('You deliver to 3 of 3');
    expect(field('fillPrice')).toBeNull();
    expect(page.querySelector('main .success')?.textContent).toContain('Saved.');
  });

  it('stops the delivery where the price is removed', async () => {
    put.mockReturnValue(of(rates.map((item) => ({ ...item, price: null }))));
    await open('/admin/settings/shipping');
    fill('rates.0.price', '');
    await submit('rates.0.price');

    expect(put.mock.calls[0][1]).toMatchObject({
      rates: [{ governorateId: 1, price: null }, {}, {}],
    });
    expect(page.querySelector('main .alert')?.textContent).toContain("don't deliver anywhere");
  });

  it('shows on the field which price the server refused', async () => {
    put.mockReturnValue(
      throwError(
        () =>
          new ApiError(400, 'validation_failed', [
            { field: 'rates[1].price', code: 'shipping_price', message: '' },
          ]),
      ),
    );
    await open('/admin/settings/shipping');
    await submit('rates.0.price');

    expect(errorOf('rates.1.price')).toContain('from 0 to 10000');
    expect(document.activeElement).toBe(field('rates.1.price'));
  });
});
