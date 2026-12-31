import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import { SessionService } from '../../core/auth/services/session.service';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { Address } from '../../core/shipping/address.models';
import { customer, loginAs } from '../../testing/users';

const cairo = { id: 1, nameEn: 'Cairo', nameAr: 'القاهرة' };
const giza = { id: 2, nameEn: 'Giza', nameAr: 'الجيزة' };

const home: Address = {
  id: 5,
  recipientName: 'Sara Ali',
  phoneNumber: '+201012345678',
  governorate: cairo,
  city: 'Nasr City',
  street: 'Abbas El Akkad',
  buildingNumber: '12',
  additionalDetails: null,
  isDefault: true,
};
const work: Address = { ...home, id: 6, city: 'Dokki', governorate: giza, isDefault: false };

const thisDevice = {
  id: 'a',
  userAgent: 'Mozilla/5.0 (Windows NT 10.0) Chrome/140.0 Safari/537.36',
  lastUsedAt: '2026-12-31T08:00:00Z',
  isCurrent: true,
};
const phone = { ...thisDevice, id: 'b', userAgent: null, isCurrent: false };

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('account area', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();
  const remove = vi.fn<Call>();

  beforeEach(async () => {
    localStorage.clear();
    answers = {
      governorates: [cairo, giza],
      addresses: [home, work],
      'addresses/6': work,
      'auth/sessions': [thisDevice, phone],
    };
    get.mockReset().mockImplementation((path) => of(answers[path.join('/')]));
    post.mockReset().mockReturnValue(of(loginAs(customer)));
    put.mockReset().mockReturnValue(of(undefined));
    remove.mockReset().mockReturnValue(of(undefined));

    // The test browser has no modal dialogs.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, put, delete: remove } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
    await TestBed.inject(SessionService).login({ email: customer.email, password: 'Passw0rd1' });
    post.mockClear();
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

  const field = (name: string) =>
    page.querySelector<HTMLInputElement>(`:is(input, select)[name="${name}"]`)!;

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event(field(name).tagName === 'SELECT' ? 'change' : 'input'));
  }

  async function submit(): Promise<void> {
    page.querySelector('app-storefront-layout main form')!.dispatchEvent(new Event('submit'));
    await settle();
  }

  async function press(text: string): Promise<void> {
    const button = [...page.querySelectorAll('main button')].find(
      (element) => element.textContent.trim() === text,
    );
    (button as HTMLButtonElement).click();
    await settle();
  }

  async function answerDialog(value: string): Promise<void> {
    const dialog = page.querySelector<HTMLDialogElement>('app-confirm-dialog dialog')!;
    expect(dialog.open).toBe(true);
    dialog.returnValue = value;
    dialog.dispatchEvent(new Event('close'));
    await settle();
  }

  const url = () => TestBed.inject(Router).url;

  it('shows the profile, and saves the changes', async () => {
    put.mockReturnValue(of({ ...customer, fullName: 'Sara Hassan' }));
    await open('/account');
    expect(url()).toBe('/account/profile');
    expect(field('phoneNumber').value).toBe('01012345678');
    expect(field('language').value).toBe('en');

    fill('fullName', 'Sara Hassan');
    fill('language', 'ar');
    await submit();

    expect(put).toHaveBeenCalledWith(['auth', 'me'], {
      fullName: 'Sara Hassan',
      phoneNumber: '01012345678',
      language: 'ar',
    });
    expect(TestBed.inject(SessionService).user()?.fullName).toBe('Sara Hassan');
    const status = () => page.querySelector('main [role="status"]')?.textContent;
    expect(status()).toContain('were saved');

    fill('fullName', 'Sara');
    await settle();
    expect(status()).toBe('');
  });

  it('lists the addresses with the default marked', async () => {
    await open('/account/addresses');

    const cards = [...page.querySelectorAll('.cards > li')].map((card) => card.textContent);
    expect(cards).toHaveLength(2);
    expect(cards[0]).toContain('Default');
    expect(cards[0]).toContain('Nasr City, Cairo');
    expect(cards[0]).not.toContain('Make default');
    expect(cards[1]).toContain('Make default');
  });

  it('makes another address the default', async () => {
    await open('/account/addresses');
    get.mockClear();

    await press('Make default');

    expect(put.mock.calls[0][0]).toEqual(['addresses', 6, 'default']);
    expect(get).toHaveBeenCalledWith(['addresses']);
  });

  it('deletes an address only after the user confirms', async () => {
    await open('/account/addresses');

    await press('Delete');
    expect(page.querySelector('app-confirm-dialog')?.textContent).toContain('Abbas El Akkad');
    await answerDialog('');
    expect(remove).not.toHaveBeenCalled();

    // The dialog has a button with the same text, but it comes after the ones of the cards.
    await press('Delete');
    await answerDialog('confirmed');
    expect(remove).toHaveBeenCalledWith(['addresses', 5]);
  });

  it('adds an address, starting with the name and number of the user', async () => {
    await open('/account/addresses/new');
    expect(field('recipientName').value).toBe('Sara Ali');
    expect(field('phoneNumber').value).toBe('01012345678');

    await submit();
    expect(page.querySelector('#governorateId-error')).not.toBeNull();
    expect(page.querySelector('#additionalDetails-error')).toBeNull();
    expect(post).not.toHaveBeenCalledWith(['addresses'], expect.anything());

    fill('governorateId', '2');
    fill('city', 'Dokki');
    fill('street', 'Tahrir');
    fill('buildingNumber', '7');
    await submit();

    expect(post).toHaveBeenCalledWith(
      ['addresses'],
      expect.objectContaining({ governorateId: 2, city: 'Dokki', buildingNumber: '7' }),
    );
    expect(url()).toBe('/account/addresses');
  });

  it('changes an address', async () => {
    await open('/account/addresses/6');
    expect(field('governorateId').value).toBe('2');

    fill('city', 'Mohandessin');
    await submit();

    expect(put).toHaveBeenCalledWith(
      ['addresses', 6],
      expect.objectContaining({ governorateId: 2, city: 'Mohandessin' }),
    );
  });

  it('explains when an address is gone', async () => {
    get.mockImplementation((path) =>
      path[1]
        ? throwError(() => new ApiError(404, 'address_not_found'))
        : of(answers[path.join('/')]),
    );
    await open('/account/addresses/99');

    expect(page.querySelector('main [role="alert"]')?.textContent).toContain("doesn't exist");
  });

  it('says on the field that the current password is wrong', async () => {
    post.mockReturnValue(throwError(() => new ApiError(422, 'wrong_password')));
    await open('/account/security');

    fill('currentPassword', 'wrong');
    fill('newPassword', 'N3w-password');
    await submit();

    expect(page.querySelector('#currentPassword-error')?.textContent).toContain('not your current');
    expect(page.querySelector('main [role="alert"]')).toBeNull();
  });

  it('empties the form after the password was changed', async () => {
    await open('/account/security');
    get.mockClear();

    fill('currentPassword', 'Passw0rd1');
    fill('newPassword', 'N3w-password');
    await submit();

    expect(post).toHaveBeenCalledWith(['auth', 'change-password'], {
      currentPassword: 'Passw0rd1',
      newPassword: 'N3w-password',
    });
    expect(field('newPassword').value).toBe('');
    expect(page.querySelector('#newPassword-error')).toBeNull();
    expect(page.querySelector('main [role="status"]')?.textContent).toContain('was changed');
    expect(get).toHaveBeenCalledWith(['auth', 'sessions']);
  });

  it('lists the devices, and signs out one that is not this one', async () => {
    await open('/account/security');
    const cards = [...page.querySelectorAll('.cards > li')].map((card) => card.textContent);
    expect(cards[0]).toContain('Chrome · Windows');
    expect(cards[0]).toContain('This device');
    expect(cards[0]).not.toContain('Sign out');
    expect(cards[1]).toContain('Unknown device');

    await press('Sign out');

    expect(remove).toHaveBeenCalledWith(['auth', 'sessions', 'b']);
  });
});
