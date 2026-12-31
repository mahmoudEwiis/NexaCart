import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { User } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { brand, category } from '../../../testing/catalog';
import { loginAs, productManager } from '../../../testing/users';

const manager: User = {
  ...productManager,
  permissions: [...productManager.permissions, 'brands.manage'],
};

const logo = { url: '/uploads/a.webp', smallUrl: '/uploads/a-small.webp' };
const fashion = category(1, 'Fashion', null, { nameAr: 'أزياء', isActive: false });
const men = category(2, 'Men', 1, { displayOrder: 3 });
const home = category(4, 'Home');
const adidas = brand(5, 'Adidas', { logo });
const nike = brand(6, 'Nike', { nameAr: 'نايكي', isActive: false });

type Call = (path: readonly (string | number)[], body?: unknown) => Observable<unknown>;

describe('categories and brands', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();
  const remove = vi.fn<Call>();
  const upload =
    vi.fn<
      (method: string, path: readonly (string | number)[], file: File) => Observable<unknown>
    >();

  beforeEach(async () => {
    localStorage.clear();
    answers = {
      'admin/categories': [fashion, home, men],
      'admin/categories/2': men,
      'admin/brands': [adidas, nike],
      'admin/brands/5': adidas,
    };
    get.mockReset().mockImplementation((path) => of(answers[path.join('/')]));
    post
      .mockReset()
      .mockImplementation((path) => of(path[0] === 'auth' ? loginAs(manager) : { id: 9 }));
    put.mockReset().mockReturnValue(of({ id: 5 }));
    remove.mockReset().mockReturnValue(of(undefined));
    upload.mockReset().mockReturnValue(of({ id: 5 }));

    // The test browser has neither modal dialogs nor addresses for files.
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
    URL.createObjectURL = () => 'blob:chosen';
    URL.revokeObjectURL = () => undefined;

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, put, delete: remove, upload } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
    await TestBed.inject(SessionService).login({ email: manager.email, password: 'Passw0rd1' });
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
    page.querySelector<HTMLInputElement>(`:is(input, select, textarea)[name="${name}"]`)!;

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event(field(name).tagName === 'SELECT' ? 'change' : 'input'));
  }

  async function chooseImage(file: File): Promise<void> {
    const picker = page.querySelector<HTMLInputElement>('input[type="file"]')!;
    // Browsers don't let scripts fill in a file, so the test stands in for the user.
    Object.defineProperty(picker, 'files', { value: [file], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await settle();
  }

  async function submit(): Promise<void> {
    page.querySelector('main form')!.dispatchEvent(new Event('submit'));
    await settle();
  }

  async function press(text: string, within: Element = page.querySelector('main')!): Promise<void> {
    [...within.querySelectorAll('button')]
      .find((element) => element.textContent.trim() === text)!
      .click();
    await settle();
  }

  async function confirm(): Promise<void> {
    const dialog = page.querySelector<HTMLDialogElement>('main dialog')!;
    dialog.returnValue = 'confirmed';
    dialog.dispatchEvent(new Event('close'));
    await settle();
  }

  const rows = () => [...page.querySelectorAll('.row')];
  /** What was added. The session also uses POST. */
  const added = () => post.mock.calls.filter(([path]) => path[0] === 'admin');
  const url = () => TestBed.inject(Router).url;
  const png = new File(['x'], 'logo.png', { type: 'image/png' });

  it('shows subcategories inside their parent, and says why they are hidden', async () => {
    await open('/admin/categories');

    expect(rows().map((row) => row.querySelector('.name')!.textContent.trim())).toEqual([
      'Fashion',
      'Men',
      'Home',
    ]);
    expect(page.querySelector('.list li ul .name')?.textContent).toContain('Men');
    expect(rows().map((row) => row.querySelector('.badge')?.textContent)).toEqual([
      'Hidden',
      'Hidden with its parent',
      undefined,
    ]);
  });

  it('uses the English name in Arabic when there is no other', async () => {
    await TestBed.inject(I18nService).select('ar');
    await open('/admin/categories');

    expect(rows()[0].textContent).toContain('أزياء');
    expect(rows()[1].textContent).toContain('Men');
  });

  it('explains why a category could not be deleted', async () => {
    remove.mockReturnValue(throwError(() => new ApiError(409, 'category_has_children')));
    await open('/admin/categories');

    await press('Delete', rows()[0]);
    expect(remove).not.toHaveBeenCalled();
    await confirm();

    expect(remove).toHaveBeenCalledWith(['admin', 'categories', 1]);
    expect(page.querySelector('main [role="alert"]')?.textContent).toContain('subcategories first');
  });

  it('adds a subcategory below the one that was chosen', async () => {
    await open('/admin/categories/new?parentId=1');
    expect(field('parentId').value).toBe('1');

    fill('name', 'Women');
    await submit();

    expect(post).toHaveBeenCalledWith(
      ['admin', 'categories'],
      expect.objectContaining({ name: 'Women', parentId: 1, displayOrder: 0, isActive: true }),
    );
    expect(added()[0][1]).not.toHaveProperty('file');
    expect(upload).not.toHaveBeenCalled();
    expect(url()).toBe('/admin/categories');
  });

  it('moves a category to the top level', async () => {
    await open('/admin/categories/2');
    expect(field('displayOrder').value).toBe('3');
    const options = [...field('parentId').querySelectorAll('option')].map((o) => o.textContent);
    expect(options).toEqual(["None, it's a main category", 'Fashion', 'Home']);

    fill('parentId', '');
    await submit();

    expect(put).toHaveBeenCalledWith(
      ['admin', 'categories', 2],
      expect.objectContaining({ name: 'Men', parentId: null, displayOrder: 3 }),
    );
  });

  it('checks the position and the address before sending', async () => {
    await open('/admin/categories/new');
    fill('name', 'Women');
    fill('displayOrder', '1.5');
    fill('slug', 'Not Valid');
    await submit();

    expect(page.querySelector('#displayOrder-error')?.textContent).toContain('0 to 9999');
    expect(page.querySelector('#slug-error')?.textContent).toContain('hyphens');
    expect(added()).toEqual([]);
  });

  it('finds brands by either name', async () => {
    await open('/admin/brands');
    expect(rows()).toHaveLength(2);
    expect(rows()[0].querySelector('img')?.getAttribute('src')).toBe(logo.smallUrl);

    fill('search', 'نايك');
    await settle();
    expect(rows().map((row) => row.textContent)).toEqual([expect.stringContaining('Nike')]);

    fill('search', 'zzz');
    await settle();
    expect(page.querySelector('.list')?.textContent).toContain('No brand has this name');
  });

  it('deletes a brand after the user confirms', async () => {
    await open('/admin/brands');
    get.mockClear();

    await press('Delete', rows()[1]);
    await confirm();

    expect(remove).toHaveBeenCalledWith(['admin', 'brands', 6]);
    expect(get).toHaveBeenCalledWith(['admin', 'brands']);
  });

  it('uploads the logo after the brand was added', async () => {
    await open('/admin/brands/new');
    fill('name', 'Puma');
    await chooseImage(png);
    expect(page.querySelector('app-image-field img')?.getAttribute('src')).toBe('blob:chosen');
    await submit();

    expect(upload).toHaveBeenCalledWith('PUT', ['admin', 'brands', 9, 'logo'], png);
    expect(url()).toBe('/admin/brands');
  });

  it('does not add the brand twice when its logo was refused', async () => {
    upload.mockReturnValueOnce(
      throwError(
        () =>
          new ApiError(400, 'validation_failed', [
            { field: 'file', code: 'image_damaged', message: '' },
          ]),
      ),
    );
    await open('/admin/brands/new');
    fill('name', 'Puma');
    await chooseImage(png);
    await submit();
    expect(page.querySelector('#file-error')?.textContent).toContain('damaged');
    expect(url()).toBe('/admin/brands/new');

    await chooseImage(png);
    await submit();

    expect(added()).toHaveLength(1);
    expect(put).toHaveBeenCalledWith(['admin', 'brands', 9], expect.anything());
    expect(url()).toBe('/admin/brands');
  });

  it('refuses files that are not images before sending anything', async () => {
    await open('/admin/brands/5');
    await chooseImage(new File(['x'], 'logo.svg', { type: 'image/svg+xml' }));
    expect(page.querySelector('#file-error')?.textContent).toContain('JPEG, PNG or WebP');

    await submit();
    expect(put).not.toHaveBeenCalled();
  });

  it('removes the logo when the brand is saved', async () => {
    await open('/admin/brands/5');
    await press('Remove');
    expect(page.querySelector('app-image-field img')).toBeNull();
    expect(remove).not.toHaveBeenCalled();

    await submit();
    expect(remove).toHaveBeenCalledWith(['admin', 'brands', 5, 'logo']);
  });

  it('says on the field that the name is taken', async () => {
    put.mockReturnValue(throwError(() => new ApiError(409, 'brand_name_taken')));
    await open('/admin/brands/5');
    fill('name', 'Nike');
    await submit();

    expect(page.querySelector('#name-error')?.textContent).toContain('already a brand');
  });
});
