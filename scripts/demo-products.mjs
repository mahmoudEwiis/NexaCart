// Fills a store with 1000 made-up products, to show it or to try it with many of them:
//   node scripts/demo-products.mjs                                 the store on this computer
//   node scripts/demo-products.mjs https://store.example           another one
//   node scripts/demo-products.mjs https://store.example --count 50
// It works through the API, as an employee would, and asks for the email and password of one. It needs Chrome, which draws
// the pictures. When it stops halfway, start it again: it goes on with the products that are missing.
import { existsSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { createInterface } from 'node:readline';
import { Writable } from 'node:stream';
import { parseArgs } from 'node:util';
import { BRANDS, COLORS, DEPARTMENTS, STYLES } from './demo-catalog.mjs';

const LOCAL_SETTINGS = new URL('../backend/src/NexaCart.API/appsettings.Local.json', import.meta.url);
const WEB = new URL('../frontend/nexacart-web/package.json', import.meta.url);
/** A small hosting can't do more at the same time. */
const WORKERS = 4;
const ATTEMPTS = 5;

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: { count: { type: 'string', default: '1000' } },
});
const address = new URL(positionals[0] ?? 'http://localhost:5100');
const isLocal = ['localhost', '127.0.0.1', '[::1]'].includes(address.hostname);
if (address.protocol !== 'https:' && !isLocal) {
  throw new Error('Use https, or anybody on the way can read the password.');
}

const types = DEPARTMENTS.flatMap((department) => department.types);
const products = plan();
const count = Number(values.count);
if (!Number.isInteger(count) || count < 1 || count > products.length) {
  throw new Error(`--count is a number from 1 to ${products.length}.`);
}

/** Every type in every style and color. Neighbours in the list differ in type and color, as in a real store. */
function plan() {
  const list = [];
  // Twice, for two series of each.
  for (const series of [1, 2]) {
    for (const [s, style] of STYLES.entries()) {
      for (const shift of COLORS.keys()) {
        for (const [t, type] of types.entries()) {
          const c = (t + shift) % COLORS.length;
          const color = COLORS[c];
          const number = list.length;
          // Looks random, but is the same each time.
          const random = (number * 7919 + 13) % 100;
          const price = Math.round((type.price * style.price * (0.9 + random / 400) * (series === 2 ? 1.1 : 1)) / 5) * 5;
          const suffix = series === 2 ? ' II' : '';
          list.push({
            type,
            style,
            color,
            brand: BRANDS[(t + s + series) % BRANDS.length],
            sku: `DEMO-${type.code}-${s + 1}${c + 1}${series}`,
            name: `${style.name} ${type.one}${suffix} - ${color.name}`,
            nameAr: `${type.oneAr} ${style.nameAr}${suffix} - ${color.nameAr}`,
            price,
            // One in four is reduced.
            compareAtPrice: random % 4 === 0 ? Math.round((price * 1.25) / 5) * 5 : null,
            // One in twenty is sold out.
            stock: random % 20 === 7 ? 0 : 5 + (random % 40),
          });
        }
      }
    }
  }
  return list;
}

/** Asks in the terminal. What is typed for a password isn't shown. */
function ask(question, isSecret = false) {
  let isMuted = false;
  const output = new Writable({
    write(chunk, encoding, done) {
      if (!isMuted) process.stdout.write(chunk, encoding);
      done();
    },
  });
  const terminal = createInterface({ input: process.stdin, output, terminal: process.stdin.isTTY });
  return new Promise((resolve) => {
    terminal.question(question, (answer) => {
      terminal.close();
      if (isSecret) process.stdout.write('\n');
      resolve(answer);
    });
    isMuted = isSecret;
  });
}

async function findCredentials() {
  const { SUPER_ADMIN_EMAIL: email, SUPER_ADMIN_PASSWORD: password } = process.env;
  if (email && password) return { email, password };
  if (isLocal && existsSync(LOCAL_SETTINGS)) {
    const { SuperAdmin: admin } = JSON.parse(readFileSync(LOCAL_SETTINGS, 'utf8').replace(/^\uFEFF/, ''));
    if (admin?.Email && admin.Password) return { email: admin.Email, password: admin.Password };
  }
  return { email: await ask('Email: '), password: await ask('Password: ', true) };
}

class ApiError extends Error {
  constructor(message, status) {
    super(message);
    this.status = status;
  }
}

async function send(method, path, body, token) {
  const isForm = body instanceof FormData;
  const response = await fetch(new URL(`/api/v1/${path}`, address), {
    method,
    headers: {
      ...(token && { Authorization: `Bearer ${token}` }),
      ...(body && !isForm && { 'Content-Type': 'application/json' }),
    },
    body: isForm ? body : body && JSON.stringify(body),
    signal: AbortSignal.timeout(60_000),
  });
  const text = await response.text();
  if (!response.ok) {
    throw new ApiError(`${method} ${path} answered ${response.status}: ${text.slice(0, 500)}`, response.status);
  }
  return JSON.parse(text).data;
}

const credentials = await findCredentials();
let session;

/** Signs in again before the token ends, only once for all workers. */
async function call(method, path, body) {
  if (!session || session.until < Date.now()) {
    session = {
      until: Date.now() + 10 * 60_000,
      token: send('POST', 'auth/login', credentials).then(({ accessToken }) => accessToken),
    };
  }
  const used = session;
  try {
    return await send(method, path, body, await used.token);
  } catch (error) {
    if (session === used && (error.status === 401 || !(error instanceof ApiError))) session = undefined;
    throw error;
  }
}

/** Finds each item by its slug, or adds it. */
async function ensure(path, items) {
  const existing = new Map((await call('GET', path)).map((item) => [item.slug, item]));
  for (const item of items) {
    if (!existing.has(item.slug)) existing.set(item.slug, await call('POST', path, item));
  }
  return existing;
}

const slugOf = (name) => name.toLowerCase().replace(/[^a-z0-9]+/g, '-');

async function openChrome() {
  let playwright;
  try {
    playwright = createRequire(WEB)('@playwright/test');
  } catch {
    throw new Error('Run "npm ci" in frontend/nexacart-web first.');
  }
  const browser = await playwright.chromium.launch({ channel: 'chrome' });
  const page = await browser.newPage({ viewport: { width: 800, height: 800 } });
  const pictures = new Map();
  let last = Promise.resolve();

  /** One at a time, because there is one page. Both series of a product have the same picture. */
  function draw({ type, style, color }) {
    const key = `${type.code} ${style.name} ${color.name}`;
    if (!pictures.has(key)) {
      last = last.then(async () => {
        await page.setContent(
          `<body style="margin:0;background:${style.background}"><svg viewBox="0 0 400 400" width="800" height="800" stroke-linecap="round" stroke-linejoin="round"><ellipse cx="200" cy="362" rx="125" ry="11" fill="#0000001c"/>${type.draw(color.fill, color.dark)}</svg>`,
        );
        return page.screenshot({ type: 'jpeg', quality: 88 });
      });
      pictures.set(key, last);
    }
    return pictures.get(key);
  }

  return { draw, close: () => browser.close() };
}

function pictureForm(picture) {
  const form = new FormData();
  form.append('file', new Blob([picture]), 'picture.jpg');
  return form;
}

const isOf = (product, sku) => product.variants.some((variant) => variant.sku.startsWith(sku));

/** Published at the very end, so that customers never see half a product, and a second run knows what is left. */
async function addProduct(item, isRepeat) {
  let product;
  if (isRepeat || started.has(item.name)) {
    const { items } = await call('GET', `admin/products?search=${item.sku}`);
    if (items.length) product = await call('GET', `admin/products/${items[0].id}`);
    if (product?.isPublished && isOf(product, item.sku)) return;
  }
  const { type, style, color } = item;
  product ??= await call('POST', 'admin/products', {
    name: item.name,
    nameAr: item.nameAr,
    description: `${type.one} in ${color.name.toLowerCase()}, from the ${style.name} line of ${item.brand.name}. A demo product: the store and its prices are not real.`,
    descriptionAr: `${type.oneAr} لون ${color.nameAr}، من مجموعة ${style.nameAr} من ${item.brand.nameAr}. منتج تجريبي: المتجر والأسعار مش حقيقيين.`,
    brandId: brands.get(slugOf(item.brand.name)).id,
    categoryIds: [categories.get(slugOf(type.name)).id],
    variants: (type.sizes ?? [null]).map((size) => ({
      sku: size ? `${item.sku}-${size}` : item.sku,
      price: item.price,
      compareAtPrice: item.compareAtPrice,
      attributes: size ? [{ attributeId: sizeAttribute.id, value: size }] : [],
    })),
  });
  if (!product.images.length) {
    await call('POST', `admin/products/${product.id}/images`, pictureForm(await chrome.draw(item)));
  }
  if (item.stock) {
    for (const [index, { id: variantId }] of product.variants.entries()) {
      await call('POST', 'admin/inventory/adjustments', {
        variantId,
        type: 'StockReceived',
        quantity: item.stock + index,
      });
    }
  }
  await call('PATCH', `admin/products/${product.id}/status`, { isPublished: true });
}

/** A hosting can restart the store, and a connection can break. What the store refuses stays refused. */
async function withPatience(work) {
  for (let attempt = 1; ; attempt++) {
    try {
      return await work(attempt > 1);
    } catch (error) {
      const isPassing = !(error instanceof ApiError) || [401, 408, 409, 429].includes(error.status) || error.status >= 500;
      if (!isPassing || attempt === ATTEMPTS) throw error;
      await new Promise((resolve) => setTimeout(resolve, 2000 * attempt));
    }
  }
}

console.log(`Store: ${address.origin}`);
const attributes = await call('GET', 'admin/product-attributes');
const sizeAttribute =
  attributes.find(({ name }) => name.toLowerCase() === 'size') ??
  (await call('POST', 'admin/product-attributes', { name: 'Size', nameAr: 'المقاس' }));
const brands = await ensure('admin/brands', BRANDS.map((brand) => ({ ...brand, slug: slugOf(brand.name) })));
const departments = await ensure(
  'admin/categories',
  DEPARTMENTS.map(({ name, nameAr, slug }, displayOrder) => ({ name, nameAr, slug, displayOrder })),
);
const categories = await ensure(
  'admin/categories',
  DEPARTMENTS.flatMap(({ slug, types: children }) =>
    children.map(({ name, nameAr }, displayOrder) => ({
      name,
      nameAr,
      slug: slugOf(name),
      parentId: departments.get(slug).id,
      displayOrder,
    })),
  ),
);

// By name, with false for those that a stopped run left unfinished.
const started = new Map();
for (let page = 1, pages = 1; page <= pages; page++) {
  const result = await call('GET', `admin/products?search=DEMO-&pageSize=100&page=${page}`);
  pages = result.totalPages;
  for (const { name, isPublished } of result.items) started.set(name, isPublished);
}
const waiting = products.slice(0, count).filter(({ name }) => !started.get(name));
console.log(`${count - waiting.length} of ${count} products are already there.`);

const chrome = await openChrome();
const failures = [];
try {
  for (const { slug, types: children } of DEPARTMENTS) {
    for (const [index, type] of [children[0], ...children].entries()) {
      const category = index ? categories.get(slugOf(type.name)) : departments.get(slug);
      if (category.image) continue;
      const picture = await chrome.draw({ type, style: STYLES[index % 5], color: COLORS[(index + 1) % 5] });
      await withPatience(() => call('PUT', `admin/categories/${category.id}/image`, pictureForm(picture)));
    }
  }

  const total = waiting.length;
  let done = 0;
  await Promise.all(
    Array.from({ length: WORKERS }, async () => {
      // Stops when the store refuses one after the other.
      while (waiting.length && failures.length < 10) {
        const item = waiting.shift();
        try {
          await withPatience((isRepeat) => addProduct(item, isRepeat));
        } catch (error) {
          failures.push(`${item.name}: ${error.message}`);
        }
        if (++done % 50 === 0 || done === total) console.log(`${done} of ${total}`);
      }
    }),
  );
} finally {
  await chrome.close();
}

if (failures.length) {
  console.error(`Not added:\n${failures.join('\n')}\nStart it again to go on with these.`);
  process.exitCode = 1;
} else {
  console.log('Ready.');
}
