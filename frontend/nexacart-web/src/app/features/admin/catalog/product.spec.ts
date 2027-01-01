import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, of, throwError } from 'rxjs';
import { routes } from '../../../app.routes';
import { ApiError } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { Permission } from '../../../core/auth/models/auth.models';
import { SessionService } from '../../../core/auth/services/session.service';
import { Product, ProductSummary } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { brand, category } from '../../../testing/catalog';
import { loginAs, productManager } from '../../../testing/users';
import {
  answerQuestion,
  controlOf,
  question,
  shownActions,
  shownToasts,
} from '../../../testing/controls';

const all: readonly Permission[] = [
  'dashboard.read',
  'products.read',
  'products.create',
  'products.update',
  'products.delete',
];

const image = (id: string, isPrimary = false) => ({
  id,
  image: { url: `/uploads/${id}.webp`, smallUrl: `/uploads/${id}-small.webp` },
  isPrimary,
});
const color = { id: '1', name: 'Color', nameAr: 'اللون' };
const size = { id: '2', name: 'Size', nameAr: null };
const nike = brand('6', 'Nike');
const men = category('2', 'Men');

const shirt: Product = {
  id: '5',
  name: 'Shirt',
  nameAr: 'قميص',
  slug: 'shirt',
  description: null,
  descriptionAr: null,
  metaTitle: null,
  metaDescription: null,
  brand: nike,
  categories: [men],
  isActive: true,
  isPublished: true,
  variants: [
    {
      id: '11',
      sku: 'SHIRT-BLACK',
      price: 250,
      compareAtPrice: 300,
      isActive: true,
      attributes: [{ attributeId: '1', value: 'Black', valueAr: 'أسود' }],
    },
    {
      id: '12',
      sku: 'SHIRT-WHITE',
      price: 260.5,
      compareAtPrice: null,
      isActive: false,
      attributes: [{ attributeId: '1', value: 'White', valueAr: null }],
    },
  ],
  images: [image('1', true), image('2')],
  rating: 4.5,
  reviewCount: 2,
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: null,
  version: 'v1',
};

const summary: ProductSummary = {
  id: '5',
  name: 'Shirt',
  nameAr: null,
  image: null,
  brand: nike,
  isActive: true,
  isPublished: false,
  variantCount: 2,
  minPrice: 250,
  maxPrice: 260.5,
  available: 3,
  stockStatus: 'LowStock',
};

type Path = readonly (string | number)[];
type Call = (path: Path, body?: unknown) => Observable<unknown>;

describe('products', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  let permissions: readonly Permission[];
  const get = vi.fn<Call>();
  const post = vi.fn<Call>();
  const put = vi.fn<Call>();
  const patch = vi.fn<Call>();
  const remove = vi.fn<Call>();
  const upload = vi.fn<(method: string, path: Path, file: File) => Observable<unknown>>();

  beforeEach(async () => {
    localStorage.clear();
    permissions = all;
    answers = {
      'admin/products': { items: [summary], page: 2, totalCount: 41, totalPages: 3 },
      'admin/products/5': shirt,
      'admin/brands': [nike],
      'admin/categories': [men],
      'admin/product-attributes': [color, size],
    };
    get.mockReset().mockImplementation((path) => of(answers[path.join('/')]));
    post
      .mockReset()
      .mockImplementation((path) =>
        of(path[0] === 'auth' ? loginAs({ ...productManager, permissions }) : shirt),
      );
    put.mockReset().mockReturnValue(of({ ...shirt, name: 'Saved shirt', version: 'v2' }));
    patch.mockReset().mockImplementation((_, body) => of({ ...shirt, ...(body as object) }));
    remove.mockReset().mockReturnValue(of(undefined));
    upload.mockReset();

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get, post, put, patch, delete: remove, upload } },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    await TestBed.inject(SessionService).login({
      email: productManager.email,
      password: 'Passw0rd1',
    });
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const field = (name: string) => controlOf<HTMLInputElement>(page, name)!;

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event(field(name).tagName === 'SELECT' ? 'change' : 'input'));
  }

  async function submit(form = 'app-product-form form'): Promise<void> {
    page.querySelector(form)!.dispatchEvent(new Event('submit'));
    await settle();
  }

  async function press(text: string): Promise<void> {
    const matches = (element: Element) =>
      element.textContent.trim() === text || element.getAttribute('aria-label') === text;
    [...page.querySelectorAll<HTMLButtonElement>('main button')].find(matches)!.click();
    await settle();
  }

  /** The page isn't stable while it waits for an answer about leaving. */
  const opened = () => question();

  async function answer(value: string): Promise<void> {
    await answerQuestion(value === 'confirmed');
    await settle();
  }

  const url = () => TestBed.inject(Router).url;
  const added = () => post.mock.calls.filter(([path]) => path[0] === 'admin');
  const errorOf = (name: string) =>
    page.querySelector(`[id="${name}-error"]`)?.textContent.trim() ?? null;

  it('finds products by the filters in the address', async () => {
    await open('/admin/products?search=shirt&status=draft&brandId=6&page=2');

    expect(get).toHaveBeenCalledWith(['admin', 'products'], {
      search: 'shirt',
      brandId: '6',
      categoryId: undefined,
      isActive: true,
      isPublished: false,
      page: 2,
    });
    expect(field('search').value).toBe('shirt');
    expect(field('status').value).toBe('draft');
    expect(field('brandId').value).toBe('6');

    const row = page.querySelector('.row')!.textContent;
    expect(row).toContain('Hidden');
    expect(row).toMatch(/3\s*Running out/);
    expect(row).toMatch(/EGP\s250\s–\sEGP\s260\.50/);
    expect(page.querySelector('app-pager [aria-current="page"]')?.textContent.trim()).toBe('2');
  });

  it('starts at the first page when the filters change', async () => {
    await open('/admin/products?search=shirt&page=2');
    fill('search', '');
    fill('categoryId', '2');
    await submit('search form');

    expect(url()).toBe('/admin/products?categoryId=2');
  });

  it('follows a choice at once, without the search button', async () => {
    await open('/admin/products?search=shirt&page=2');
    fill('status', 'draft');
    await settle();

    expect(url()).toBe('/admin/products?search=shirt&status=draft');
  });

  it('only offers what the employee may do', async () => {
    permissions = ['dashboard.read', 'products.read'];
    await open('/admin/products');

    expect(page.querySelector('.row')).not.toBeNull();
    // Only the name, which opens the details.
    expect(page.querySelectorAll('.row :is(a, button)')).toHaveLength(1);
    expect(page.querySelector('.row a')!.getAttribute('href')).toBe('/admin/products/5');
    expect(page.querySelector('a[href="/admin/products/new"]')).toBeNull();

    await harness.navigateByUrl('/admin/products/5/edit');
    expect(page.querySelector('app-forbidden')).not.toBeNull();
  });

  it('hides a product from the store at once, and takes it back', async () => {
    answers['admin/products'] = {
      items: [{ ...summary, isPublished: true }],
      page: 1,
      totalCount: 1,
      totalPages: 1,
    };
    await open('/admin/products?status=published');
    const button = page.querySelector<HTMLButtonElement>('[aria-label="Hide from the store"]')!;
    button.focus();
    await press('Hide from the store');

    expect(patch).toHaveBeenLastCalledWith(['admin', 'products', '5', 'status'], {
      isPublished: false,
    });
    expect(page.querySelector('.row p-tag')!.textContent).toContain('Hidden');
    expect(shownToasts()).toEqual(['Shirt is now hidden from the store.']);
    // The same button shows it again, so the keyboard stays where it was.
    expect(button.getAttribute('aria-label')).toBe('Show in the store');
    expect(document.activeElement).toBe(button);

    shownActions().at(-1)!();
    await settle();
    expect(patch).toHaveBeenLastCalledWith(['admin', 'products', '5', 'status'], {
      isPublished: true,
    });
    expect(page.querySelector('.row p-tag')!.textContent).toContain('Published');
  });

  it('keeps showing a product that could not be hidden', async () => {
    answers['admin/products'] = {
      items: [{ ...summary, isPublished: true }],
      page: 1,
      totalCount: 1,
      totalPages: 1,
    };
    patch.mockReturnValue(throwError(() => new ApiError(404, 'product_not_found')));
    await open('/admin/products');
    await press('Hide from the store');

    expect(page.querySelector('.row p-tag')!.textContent).toContain('Published');
    expect(shownToasts()).toHaveLength(1);
  });

  it('has no quick button for an archived product', async () => {
    answers['admin/products'] = {
      items: [{ ...summary, isActive: false }],
      page: 1,
      totalCount: 1,
      totalPages: 1,
    };
    await open('/admin/products');

    expect(page.querySelector('.row')!.textContent).toContain('Archived');
    expect(page.querySelector('[aria-label="Show in the store"]')).toBeNull();
    expect(page.querySelector('.row [aria-label="Edit"]')).not.toBeNull();
  });

  it('adds a simple product as a draft, and continues with its images', async () => {
    await open('/admin/products/new');
    await submit();
    expect(errorOf('name')).toContain('Fill in');
    expect(errorOf('variants.0.price')).toContain('Fill in');
    expect(added()).toEqual([]);

    fill('name', 'Coffee mug');
    fill('variants.0.price', '99.5');
    page.querySelector<HTMLInputElement>('[name="categoryIds"][type="checkbox"]')!.click();
    await submit();

    expect(added()[0]).toEqual([
      ['admin', 'products'],
      expect.objectContaining({
        name: 'Coffee mug',
        brandId: null,
        categoryIds: ['2'],
        isActive: true,
        isPublished: false,
        variants: [
          {
            id: null,
            sku: 'COFFEE-MUG',
            price: 99.5,
            compareAtPrice: null,
            isActive: true,
            attributes: [],
          },
        ],
      }),
    ]);
    expect(url()).toBe('/admin/products/5/edit');
    expect(page.querySelector('app-product-images')).not.toBeNull();
  });

  it('saves again with the version that the server returned', async () => {
    await open('/admin/products/5/edit');
    expect(field('variants.1.price').value).toBe('260.5');
    fill('variants.1.price', '270');
    await submit();

    expect(put).toHaveBeenCalledWith(
      ['admin', 'products', '5'],
      expect.objectContaining({
        version: 'v1',
        isPublished: true,
        variants: [shirt.variants[0], { ...shirt.variants[1], price: 270 }],
      }),
    );
    expect(page.querySelector('h1')?.textContent).toContain('Saved shirt');
    expect(shownToasts()[0]).toContain('was saved');

    await submit();
    expect(put.mock.lastCall![1]).toMatchObject({ version: 'v2' });
  });

  it('adds a value and names its variant', async () => {
    await open('/admin/products/5/edit');
    await press('Add a value');
    fill('choices.0.values.2.value', 'Red');
    field('choices.0.values.2.value').dispatchEvent(new Event('focusout', { bubbles: true }));
    await settle();

    const legends = [...page.querySelectorAll('legend')].map((legend) => legend.textContent.trim());
    expect(legends).toContain('Red');
    expect(field('variants.2.sku').value).toBe('SHIRT-RED');
    expect(field('variants.2.price').value).toBe('250');
  });

  it('adds a new attribute without leaving the product', async () => {
    post.mockImplementation((path) =>
      of(path[0] === 'auth' ? loginAs({ ...productManager, permissions }) : { ...size, id: '3' }),
    );
    await open('/admin/products/5/edit');
    await press('New attribute');
    fill('attributeName', 'Material');
    await submit('app-attribute-dialog form');

    expect(added()[0]).toEqual([['admin', 'product-attributes'], { name: 'Material', nameAr: '' }]);
    expect(field('choices.1.values.0.value')).not.toBeNull();
  });

  it('marks the SKU that another product uses', async () => {
    put.mockReturnValue(
      throwError(
        () =>
          new ApiError(409, 'sku_taken', [
            { field: 'variants[1].sku', code: 'sku_taken', message: '' },
          ]),
      ),
    );
    await open('/admin/products/5/edit');
    await submit();

    expect(errorOf('variants.1.sku')).toContain('Another product');
    expect(errorOf('variants.0.sku')).toBeNull();
  });

  it('explains that someone else changed the product', async () => {
    put.mockReturnValue(throwError(() => new ApiError(409, 'product_changed')));
    await open('/admin/products/5/edit');
    await submit();

    expect(page.querySelector('form [role="alert"]')?.textContent).toContain('Someone else');
  });

  it('asks before losing changes', async () => {
    await open('/admin/products/5/edit');
    fill('name', 'Another name');

    const leaving = harness.navigateByUrl('/admin/dashboard');
    await opened();
    await answer('');
    await leaving;
    expect(url()).toBe('/admin/products/5/edit');

    const leavingAgain = harness.navigateByUrl('/admin/dashboard');
    await opened();
    await answer('confirmed');
    await leavingAgain;
    expect(url()).toBe('/admin/dashboard');
  });

  it('leaves without a question when nothing was changed', async () => {
    await open('/admin/products/5/edit');
    await harness.navigateByUrl('/admin/dashboard');

    expect(url()).toBe('/admin/dashboard');
  });

  it('uploads the images one by one, and says which ones failed', async () => {
    const png = (name: string) => new File(['x'], name, { type: 'image/png' });
    upload
      .mockReturnValueOnce(of([...shirt.images, image('3')]))
      .mockReturnValueOnce(
        throwError(
          () =>
            new ApiError(400, 'validation_failed', [
              { field: 'file', code: 'image_damaged', message: '' },
            ]),
        ),
      );
    await open('/admin/products/5/edit');
    const picker = page.querySelector<HTMLInputElement>('app-product-images input[type="file"]')!;
    Object.defineProperty(picker, 'files', {
      value: [png('a.png'), new File(['x'], 'b.gif', { type: 'image/gif' }), png('c.png')],
    });
    picker.dispatchEvent(new Event('change'));
    await settle();

    expect(upload.mock.calls.map(([, , file]) => file.name)).toEqual(['a.png', 'c.png']);
    expect(page.querySelectorAll('app-product-images ol > li')).toHaveLength(3);
    const problems = [...page.querySelectorAll('app-product-images [role="alert"] li')].map(
      (item) => item.textContent.trim(),
    );
    expect(problems[0]).toMatch(/b\.gif.*JPEG, PNG or WebP/s);
    expect(problems[1]).toMatch(/c\.png.*damaged/s);
  });

  it('arranges images, and does nothing at the ends', async () => {
    put.mockReturnValue(of([image('2'), image('1', true)]));
    await open('/admin/products/5/edit');
    await press('Move image 1 earlier');
    expect(put).not.toHaveBeenCalled();

    await press('Move image 1 later');
    expect(put).toHaveBeenCalledWith(['admin', 'products', '5', 'images', 'order'], {
      imageIds: ['2', '1'],
    });
    expect(page.querySelector('app-product-images img')?.getAttribute('src')).toContain('2-small');
  });

  it('deletes an image after the user confirms', async () => {
    remove.mockReturnValue(of([image('2', true)]));
    await open('/admin/products/5/edit');
    await press('Delete image 1');
    expect(remove).not.toHaveBeenCalled();
    await answer('confirmed');

    expect(remove).toHaveBeenCalledWith(['admin', 'products', '5', 'images', '1']);
    expect(page.querySelectorAll('app-product-images ol > li')).toHaveLength(1);
  });

  it('explains why an attribute could not be deleted', async () => {
    remove.mockReturnValue(throwError(() => new ApiError(409, 'attribute_in_use')));
    await open('/admin/products/attributes');
    await press('Delete');
    await answer('confirmed');

    expect(remove).toHaveBeenCalledWith(['admin', 'product-attributes', '1']);
    expect(shownToasts()[0]).toContain('Products use');
  });
});
