// Checks a store that runs in containers: node .github/scripts/check-store.mjs <address> [brand]
// Prints the id of a brand with a logo. With that id, it checks that the brand survived a new start instead.
import assert from 'node:assert/strict';

const [address, brandId] = process.argv.slice(2);
const { SUPER_ADMIN_EMAIL: email, SUPER_ADMIN_PASSWORD: password } = process.env;

const get = (path, headers) => fetch(new URL(path, address), { headers });

async function call(method, path, token, body) {
  const isForm = body instanceof FormData;
  const response = await fetch(new URL(`/api/v1/${path}`, address), {
    method,
    headers: {
      ...(token && { Authorization: `Bearer ${token}` }),
      ...(body && !isForm && { 'Content-Type': 'application/json' }),
    },
    body: isForm ? body : body && JSON.stringify(body),
  });
  const text = await response.text();
  assert.ok(response.ok, `${method} ${path} answered ${response.status}: ${text}`);
  return JSON.parse(text).data;
}

// The pages.
for (const path of ['/', '/products/some-product']) {
  const page = await get(path);
  assert.equal(page.status, 200);
  assert.match(await page.text(), /<app-root>/);
  assert.equal(page.headers.get('cache-control'), 'no-cache');
  assert.equal(page.headers.get('x-frame-options'), 'DENY');
  assert.equal(page.headers.get('x-content-type-options'), 'nosniff');
  assert.equal(page.headers.get('content-security-policy'), "frame-ancestors 'none'");
}
const script = /src="(main-[^"]+\.js)"/.exec(await (await get('/')).text())[1];
const file = await get(`/${script}`, { 'Accept-Encoding': 'gzip' });
assert.equal(file.status, 200);
assert.equal(file.headers.get('content-encoding'), 'gzip');
assert.match(file.headers.get('content-type'), /javascript/);
assert.match(file.headers.get('cache-control'), /immutable/);
const old = await get('/main-AAAAAAAA.js');
assert.equal(old.status, 404);
assert.doesNotMatch(old.headers.get('cache-control') ?? '', /immutable/);

// The API behind them, with each header only once.
const status = await get('/api/v1/status');
assert.equal(status.status, 200);
assert.equal(status.headers.get('x-frame-options'), 'DENY');
assert.equal((await get('/api/v1/nothing-here')).status, 404);

const { accessToken: token } = await call('POST', 'auth/login', null, { email, password });
if (!brandId) {
  // 64 by 64 pixels of one color.
  const png =
    'iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAAAAACPAi4CAAAAG0lEQVR4nO3BgQAAAADDoPlT3+AEVQEAAAB8AxBAAAFGOA0dAAAAAElFTkSuQmCC';
  const { id } = await call('POST', 'admin/brands', token, { name: 'Container brand' });
  const form = new FormData();
  form.append('file', new Blob([Buffer.from(png, 'base64')]), 'logo.png');
  await call('PUT', `admin/brands/${id}/logo`, token, form);

  // A link in an email, which needs the keys.
  await call('POST', 'auth/register', null, {
    fullName: 'Sara Ali',
    email: 'sara@example.com',
    phoneNumber: '01012345678',
    password: 'Passw0rd1',
  });
  const report = await fetch(new URL('/api/v1/admin/reports/Sales/excel', address), {
    headers: { Authorization: `Bearer ${token}` },
  });
  assert.equal(report.status, 200);
  console.log(id);
}

const brands = await call('GET', 'admin/brands', token);
const { logo } = (brands.items ?? brands).find((brand) => !brandId || brand.id === Number(brandId));
const image = await get(logo.url);
assert.equal(image.status, 200);
assert.equal(image.headers.get('content-type'), 'image/webp');
