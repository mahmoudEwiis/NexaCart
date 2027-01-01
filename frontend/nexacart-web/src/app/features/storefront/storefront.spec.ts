import { TestBed } from '@angular/core/testing';
import { Meta, Title } from '@angular/platform-browser';
import { Router, TitleStrategy, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { controlOf } from '../../testing/controls';
import { routes } from '../../app.routes';
import { ApiError } from '../../core/api/models/api-error';
import { ApiService } from '../../core/api/services/api.service';
import {
  StoreCategory,
  StoreProduct,
  StoreProductSummary,
  StoreVariant,
} from '../../core/catalog/store.models';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from '../../core/i18n/services/translated-title-strategy';

const category = (
  id: string,
  name: string,
  children: readonly StoreCategory[] = [],
): StoreCategory => ({
  id,
  name,
  nameAr: null,
  slug: name.toLowerCase(),
  description: null,
  descriptionAr: null,
  image: null,
  children,
});
// Ids in an address have to look like one.
const NIKE = '6f9619ff-8b86-4d01-b42d-00cf4fc964f6';
const ADIDAS = '7f9619ff-8b86-4d01-b42d-00cf4fc964f7';

const nike = { id: NIKE, name: 'Nike', nameAr: 'نايكي', slug: 'nike', logo: null };
const adidas = { id: ADIDAS, name: 'Adidas', nameAr: null, slug: 'adidas', logo: null };
const men = category('2', 'Men');
const fashion = category('1', 'Fashion', [men]);

const summary = (id: string, changes: Partial<StoreProductSummary> = {}): StoreProductSummary => ({
  id,
  name: `Product ${id}`,
  nameAr: null,
  slug: `product-${id}`,
  image: { url: `/uploads/${id}.webp`, smallUrl: `/uploads/${id}-small.webp` },
  brand: nike,
  price: 250,
  maxPrice: 250,
  compareAtPrice: null,
  inStock: true,
  variantId: null,
  rating: null,
  reviewCount: 0,
  ...changes,
});

const variant = (id: string, color: string, colorAr: string, price: number): StoreVariant => ({
  id,
  sku: `SHIRT-${color.toUpperCase()}`,
  price,
  compareAtPrice: id === '1' ? 300 : null,
  attributes: [
    { attributeId: '1', name: 'Color', nameAr: 'اللون', value: color, valueAr: colorAr },
  ],
  stock: 'InStock',
  quantityLeft: null,
});
const shirt: StoreProduct = {
  id: '5',
  name: 'Shirt',
  nameAr: 'قميص',
  slug: 'shirt',
  description: 'Soft cotton',
  descriptionAr: null,
  metaTitle: 'Buy a shirt',
  metaDescription: 'The best shirt',
  brand: nike,
  categories: [men],
  variants: [variant('1', 'Black', 'أسود', 250), variant('2', 'White', 'أبيض', 260.5)],
  images: [
    {
      id: '1',
      image: { url: '/uploads/1.webp', smallUrl: '/uploads/1-small.webp' },
      isPrimary: false,
    },
    {
      id: '2',
      image: { url: '/uploads/2.webp', smallUrl: '/uploads/2-small.webp' },
      isPrimary: true,
    },
  ],
  rating: null,
  reviewCount: 0,
};

const listOf = (items: readonly StoreProductSummary[], page = 1, totalPages = 1) => ({
  items,
  page,
  totalPages,
  totalCount: items.length + (totalPages - 1) * 20,
});

type Get = (path: readonly (string | number)[], query?: unknown) => Observable<unknown>;

describe('storefront', () => {
  let harness: RouterTestingHarness;
  let page: HTMLElement;
  let answers: Record<string, unknown>;
  const get = vi.fn<Get>();

  beforeEach(async () => {
    localStorage.clear();
    answers = {
      categories: [fashion, category('3', 'Phones')],
      brands: [adidas, nike],
      products: listOf([summary('1'), summary('2')]),
      'products/slug/shirt': shirt,
      'products/5/related': [summary('9')],
      'products/5/reviews': listOf([]),
    };
    get.mockReset().mockImplementation((path) => {
      const answer = answers[path.join('/')];
      return answer instanceof Error ? throwError(() => answer) : of(answer);
    });
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        { provide: ApiService, useValue: { get } },
        { provide: TitleStrategy, useExisting: TranslatedTitleStrategy },
      ],
    });
    await TestBed.inject(I18nService).select('en');
  });

  async function open(url: string): Promise<void> {
    harness = await RouterTestingHarness.create(url);
    page = harness.fixture.nativeElement as HTMLElement;
    await harness.fixture.whenStable();
  }

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    await harness.fixture.whenStable();
  }

  const url = () => TestBed.inject(Router).url;
  const title = () => TestBed.inject(Title).getTitle();
  const text = (selector: string) =>
    page.querySelector(selector)?.textContent.replace(/\s+/g, ' ').trim();
  const lastQuery = () =>
    get.mock.calls.filter(([path]) => path.join('/') === 'products').at(-1)?.[1];
  const field = (name: string) =>
    page.querySelector<HTMLInputElement>(`main input[name="${name}"]`)!;

  function fill(name: string, value: string): void {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
  }

  async function submit(form: string): Promise<void> {
    page.querySelector(form)!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  }

  async function follow(label: string): Promise<void> {
    const links = [...page.querySelectorAll<HTMLElement>('main :is(a, button)')];
    links.find((link) => link.textContent.trim() === label)!.click();
    await settle();
  }

  describe('home page', () => {
    it('shows the categories, the offers and the newest products', async () => {
      await open('/');

      const headings = [...page.querySelectorAll('main h2')].map((h) => h.textContent);
      expect(headings).toEqual(['Categories', 'Offers', 'New arrivals']);
      expect(page.querySelector('main app-product-grid-skeleton')).toBeNull();
      expect(page.querySelector('main a[href="/categories/fashion"]')).not.toBeNull();
      expect(get).toHaveBeenCalledWith(['products'], { onSale: true, pageSize: 8, sort: 'Newest' });
    });

    it('shows where the products will be while they load', async () => {
      const products = new Subject<unknown>();
      const answer = get.getMockImplementation()!;
      get.mockImplementation((path) => (path[0] === 'products' ? products : answer(path)));
      // It only settles once everything is there.
      harness = await RouterTestingHarness.create('/');
      page = harness.fixture.nativeElement as HTMLElement;
      await vi.waitFor(() => expect(text('main [role="status"]')).toBe('Loading…'));
      expect(page.querySelectorAll('main app-product-grid-skeleton .card')).toHaveLength(8);

      products.next(answers['products']);
      products.complete();
      await settle();
      expect(page.querySelector('main app-product-grid-skeleton')).toBeNull();
      expect(page.querySelectorAll('main article')).toHaveLength(4);
    });

    it('leaves out what is empty', async () => {
      answers['products'] = listOf([]);
      answers['categories'] = [];
      await open('/');

      expect(page.querySelector('main h1')).not.toBeNull();
      expect(page.querySelector('main h2')).toBeNull();
    });

    it('can be loaded again after a failure', async () => {
      const products = answers['products'];
      answers['products'] = new ApiError(0, 'network_error');
      await open('/');
      expect(text('main [role="alert"]')).toContain("Can't reach the server");

      answers['products'] = products;
      await follow('Try again');
      expect(page.querySelectorAll('main article')).toHaveLength(4);
    });
  });

  describe('product cards', () => {
    it('show the lowest price, and what it was reduced from', async () => {
      answers['products'] = listOf([
        summary('1', { price: 199, maxPrice: 300 }),
        summary('2', { price: 200, maxPrice: 200, compareAtPrice: 300, image: null, brand: null }),
        summary('3', { inStock: false }),
      ]);
      await open('/products');

      const prices = [...page.querySelectorAll('main app-price')].map((price) =>
        price.textContent.replace(/\s+/g, ' ').trim(),
      );
      expect(prices[0]).toBe('From EGP 199');
      expect(prices[1]).toBe('Price EGP 200 Old price EGP 300');
      expect(text('.saving')).toBe('33% off');
      expect(page.querySelector('article a')?.getAttribute('href')).toBe('/products/product-1');
      expect(page.querySelector('article img')?.getAttribute('fetchpriority')).toBe('high');
      const soldOut = [...page.querySelectorAll('article')].map(
        (card) => card.querySelector('.out') !== null,
      );
      expect(soldOut).toEqual([false, false, true]);
    });
  });

  describe('product list', () => {
    it('asks for what the address says', async () => {
      await open(
        `/products?search=shoe&brandIds=${NIKE}&brandIds=${ADIDAS}&minPrice=100&maxPrice=500&onSale=true&sort=price-asc&page=2`,
      );

      expect(lastQuery()).toEqual({
        search: 'shoe',
        categoryId: undefined,
        brandIds: [NIKE, ADIDAS],
        minPrice: 100,
        maxPrice: 500,
        onSale: true,
        inStock: false,
        minRating: null,
        sort: 'PriceAsc',
        page: 2,
      });
      expect(text('main h1')).toBe('Results for “shoe”');
      expect(title()).toBe('Results for “shoe” · NexaCart');
      expect(field('minPrice').value).toBe('100');
      expect(field('onSale').checked).toBe(true);
      expect(page.querySelectorAll('main input[name="brandIds"]:checked')).toHaveLength(2);
      expect(page.querySelector<HTMLInputElement>('header input[name="search"]')?.value).toBe(
        'shoe',
      );
    });

    it('ignores what makes no sense in the address', async () => {
      await open('/products?brandIds=x&minPrice=900&maxPrice=20&onSale=1&sort=best&page=-3');

      expect(lastQuery()).toMatchObject({
        brandIds: [],
        minPrice: 20,
        maxPrice: 900,
        onSale: false,
        sort: 'Newest',
        page: 1,
      });
    });

    it('applies the filters together, from the first page', async () => {
      await open('/products?search=shoe&sort=price-asc&page=2');
      fill('minPrice', '100');
      page.querySelector<HTMLInputElement>(`main input[name="brandIds"][value="${NIKE}"]`)!.click();
      expect(url()).toContain('page=2');
      await submit('main search form');

      expect(url()).toBe(`/products?search=shoe&sort=price-asc&brandIds=${NIKE}&minPrice=100`);

      await follow('Clear filters');
      expect(url()).toBe('/products?search=shoe&sort=price-asc');
      expect(field('minPrice').value).toBe('');
    });

    it('can leave out what is sold out', async () => {
      await open('/products');
      field('inStock').click();
      await submit('main search form');

      expect(url()).toBe('/products?inStock=true');
      expect(lastQuery()).toMatchObject({ inStock: true });
      expect(field('inStock').checked).toBe(true);
    });

    it('can ask for a rating', async () => {
      answers['products'] = listOf([summary('1', { rating: 4.5, reviewCount: 2 }), summary('2')]);
      await open('/products?minRating=9');
      expect(lastQuery()).toMatchObject({ minRating: null });
      expect(page.querySelectorAll('article app-rating')).toHaveLength(1);
      expect(text('article app-rating')).toContain('4.5 (2)');

      page.querySelectorAll<HTMLInputElement>('main input[name="minRating"]')[1].click();
      await submit('main search form');
      expect(url()).toBe('/products?minRating=4');
      expect(lastQuery()).toMatchObject({ minRating: 4 });
      expect(text('.results')).toContain('Clear filters');
    });

    it('explains a price that is not a number', async () => {
      await open('/products');
      fill('maxPrice', 'cheap');
      await submit('main search form');

      expect(text('#maxPrice-error')).toBe('Enter an amount, such as 250.');
      expect(url()).toBe('/products');
    });

    it('sorts, from the first page', async () => {
      await open('/products?page=3&onSale=true');
      const sort = controlOf(page, 'sort')!;
      expect(sort.value).toBe('newest');

      sort.value = 'price-desc';
      await settle();
      expect(url()).toBe('/products?onSale=true&sort=price-desc');
      expect(text('.sort .p-select-label')).toBe('Highest price');
    });

    it('shows what was chosen, and removes one of them', async () => {
      await open(`/products?brandIds=${NIKE}&minPrice=100&maxPrice=900&minRating=4&page=2`);
      const plain = (value?: string | null) => value?.replace(/\s+/g, ' ').trim();
      const chips = () =>
        [...page.querySelectorAll('.chosen p-chip')].map((chip) => plain(chip.textContent));
      expect(chips()).toEqual(['Nike', 'EGP 100 to EGP 900', '4 stars and more']);

      const cross = page.querySelector<HTMLElement>('.chosen li:nth-child(2) [role="button"]')!;
      expect(plain(cross.getAttribute('aria-label'))).toBe('Remove filter: EGP 100 to EGP 900');
      cross.click();
      await settle();
      expect(url()).toBe(`/products?brandIds=${NIKE}&minRating=4`);
      expect(chips()).toHaveLength(2);
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('fills in the prices with the slider', async () => {
      await open('/products?maxPrice=900');
      const [low, high] = page.querySelectorAll<HTMLElement>('main [role="slider"]');
      expect(low.getAttribute('aria-label')).toBe('Price in EGP: From');
      expect(high.getAttribute('aria-valuenow')).toBe('900');

      low.dispatchEvent(new KeyboardEvent('keydown', { code: 'ArrowUp' }));
      await settle();
      expect(field('minPrice').value).toBe('50');

      fill('maxPrice', '300');
      await settle();
      expect(high.getAttribute('aria-valuenow')).toBe('300');
      await submit('main search form');
      expect(url()).toBe('/products?maxPrice=300&minPrice=50');
    });

    it('opens the part with a mistake', async () => {
      await open('/products');
      fill('maxPrice', 'cheap');
      const header = page.querySelector<HTMLElement>('p-accordion-header')!;
      header.click();
      await settle();
      expect(header.getAttribute('aria-expanded')).toBe('false');

      await submit('main search form');
      expect(header.getAttribute('aria-expanded')).toBe('true');
      expect(document.activeElement).toBe(field('maxPrice'));
    });

    it('leads to the other pages', async () => {
      answers['products'] = listOf([summary('1')], 2, 3);
      await open('/products?page=2&onSale=true');
      expect(text('app-pager [aria-current="page"]')).toBe('2');

      page.querySelector<HTMLElement>('app-pager .p-paginator-next')!.click();
      await settle();
      expect(url()).toBe('/products?page=3&onSale=true');
      expect(document.activeElement?.tagName).toBe('H1');
    });

    it('keeps the last list until the next one arrives', async () => {
      await open('/products');
      const next = new Subject<unknown>();
      get.mockReturnValue(next);
      await harness.navigateByUrl('/products?sort=price-asc');
      expect(page.querySelectorAll('main article')).toHaveLength(2);
      expect(page.querySelector('.results')?.getAttribute('aria-busy')).toBe('true');

      next.next(listOf([summary('3')]));
      next.complete();
      await settle();
      expect(page.querySelectorAll('main article')).toHaveLength(1);
    });

    it('says when nothing matches', async () => {
      answers['products'] = listOf([]);
      await open('/products?search=nothing');
      expect(text('.results')).toContain('No products match');

      await harness.navigateByUrl('/products');
      expect(text('.results')).toContain('no products here yet');
    });

    it('leads back from a page after the last one', async () => {
      answers['products'] = listOf([], 9, 3);
      await open('/products?page=9&onSale=true');
      await follow('Go to the first page');

      expect(url()).toBe('/products?onSale=true');
    });

    it('starts a new search from every page', async () => {
      await open(`/products?brandIds=${NIKE}&page=2`);
      page.querySelector<HTMLInputElement>('header input[name="search"]')!.value = ' red shoe ';
      await submit('header search form');

      expect(url()).toBe('/products?search=red%20shoe');
    });
  });

  describe('category page', () => {
    it('shows its products, where it is, and what is below it', async () => {
      await open('/categories/fashion?onSale=true');

      expect(lastQuery()).toMatchObject({ categoryId: '1', onSale: true });
      expect(title()).toBe('Fashion · NexaCart');
      expect(text('.chips')).toBe('Men');

      await follow('Men');
      expect(url()).toBe('/categories/men?onSale=true');
      expect(lastQuery()).toMatchObject({ categoryId: '2', onSale: true });
      const trail = [...page.querySelectorAll('app-breadcrumbs a')].map((a) =>
        a.textContent.trim(),
      );
      expect(trail).toEqual(['Categories', 'Fashion', 'Men']);
      expect(text('app-breadcrumbs [aria-current="page"]')).toBe('Men');
    });

    it('is not found when customers can not see it', async () => {
      await open('/categories/hidden');

      expect(page.querySelector('app-not-found')).not.toBeNull();
      expect(lastQuery()).toBeUndefined();
    });

    it('lists all categories with what is below them', async () => {
      await open('/categories');

      const links = [...page.querySelectorAll('main a')].map((a) => a.getAttribute('href'));
      expect(links).toEqual(['/categories/fashion', '/categories/men', '/categories/phones']);
    });
  });

  describe('product page', () => {
    /** Presses one of the values of a variant. */
    async function choose(value: string): Promise<void> {
      [...page.querySelectorAll<HTMLElement>('app-variant-picker [role="button"]')]
        .find((button) => button.textContent.trim().startsWith(value))!
        .click();
      await settle();
    }

    it('shows the product with its first variant', async () => {
      await open('/products/shirt');

      expect(text('main h1')).toBe('Shirt');
      expect(text('.info app-price')).toBe('Price EGP 250 Old price EGP 300 16% off');
      expect(text('.sku')).toBe('Product code: SHIRT-BLACK');
      expect(text('.description')).toBe('Soft cotton');
      expect(page.querySelector('.brand')?.getAttribute('href')).toBe(`/products?brandIds=${NIKE}`);
      expect(text('app-breadcrumbs')).toContain('Men');
      expect(page.querySelector('app-product-grid a')?.getAttribute('href')).toBe(
        '/products/product-9',
      );
      expect(title()).toBe('Buy a shirt · NexaCart');
      expect(TestBed.inject(Meta).getTag('name="description"')?.content).toBe('The best shirt');

      await harness.navigateByUrl('/categories');
      expect(title()).toBe('Categories · NexaCart');
      expect(TestBed.inject(Meta).getTag('name="description"')).toBeNull();
    });

    it('changes the price and the code with the variant', async () => {
      await open('/products/shirt');
      await choose('White');

      expect(text('.info app-price')).toBe('EGP 260.50');
      expect(text('.sku')).toContain('SHIRT-WHITE');
      expect(text('app-variant-picker .label')).toBe('Color: White');
      expect(text('app-variant-picker [aria-pressed="true"]')).toBe('White');
    });

    it('starts with a variant that is in stock, and marks the others', async () => {
      answers['products/slug/shirt'] = {
        ...shirt,
        variants: [
          { ...shirt.variants[0], stock: 'OutOfStock' },
          { ...shirt.variants[1], stock: 'LowStock', quantityLeft: 3 },
        ],
      };
      await open('/products/shirt');
      expect(text('.sku')).toContain('SHIRT-WHITE');
      expect(text('.stock')).toBe('Only 3 left');
      expect(text('.sold-out')).toBe('Black (Out of stock)');

      // Its price can still be seen.
      await choose('Black');
      expect(text('.stock')).toBe('Out of stock');
      expect(text('.info app-price')).toContain('EGP 250');
    });

    it('starts with the main image, and shows the others', async () => {
      await open('/products/shirt');
      const main = () => page.querySelector('.main img')?.getAttribute('src');
      expect(main()).toBe('/uploads/2.webp');

      page.querySelector<HTMLElement>('[aria-label="Show image 1 of 2"]')!.click();
      await settle();
      expect(main()).toBe('/uploads/1.webp');
      expect(page.querySelector('[aria-pressed="true"]')?.getAttribute('aria-label')).toContain(
        '1',
      );

      page.querySelector<HTMLElement>('button[aria-label="Previous image"]')!.click();
      await settle();
      expect(main()).toBe('/uploads/2.webp');
      expect(page.querySelector('[aria-pressed="true"]')?.getAttribute('aria-label')).toContain(
        '2',
      );
    });

    it('has the details and the reviews behind tabs', async () => {
      await open('/products/shirt');
      const tabs = [...page.querySelectorAll<HTMLElement>('[role="tab"]')];
      const shown = () => text('[role="tabpanel"]:not([hidden]) h2');
      expect(shown()).toBe('Details');

      tabs[1].click();
      await settle();
      expect(shown()).toBe('Reviews');
      expect(tabs.map((tab) => tab.ariaSelected ?? tab.getAttribute('aria-selected'))).toEqual([
        'false',
        'true',
      ]);
    });

    it('is in Arabic where there is Arabic, and in English elsewhere', async () => {
      await TestBed.inject(I18nService).select('ar');
      await open('/products/shirt');

      expect(text('main h1')).toBe('قميص');
      expect(text('app-variant-picker .label')).toBe('اللون: أسود');
      expect(text('p-selectbutton')).toBe('أسودأبيض');
      expect(text('.description')).toBe('Soft cotton');
      expect(title()).toBe('قميص · NexaCart');
    });

    it('explains that a product is not in the store', async () => {
      answers['products/slug/old'] = new ApiError(404, 'product_not_found');
      await open('/products/old');

      expect(text('main h1')).toBe("This product isn't available");
      expect(page.querySelector('main [role="alert"]')).toBeNull();
    });
  });
});
