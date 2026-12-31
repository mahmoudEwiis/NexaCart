import { expect, test } from './store';

// With the test provider of the API, which takes no money. Its page is outside of the web application, as that of a
// real provider is.
test('a customer pays online after a declined attempt', async ({ customer, employee }) => {
  const product = await employee.addProduct();
  const { page } = customer;
  await customer.addToCart(product, 2);
  await page.getByRole('link', { name: 'Checkout' }).click();
  await page.getByRole('radio', { name: /Online payment/ }).check();
  await page.getByRole('button', { name: 'Place order' }).click();

  await expect(page.getByRole('heading', { name: 'Test payment' })).toBeVisible();
  await page.getByRole('button', { name: 'Decline' }).click();
  await expect(page.getByRole('heading', { name: "The payment didn't go through" })).toBeVisible();
  // The pieces stay reserved while the customer can still pay.
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 2 });

  await page.getByRole('button', { name: 'Pay now' }).click();
  await expect(page.getByRole('heading', { name: 'Test payment' })).toBeVisible();
  await page.getByRole('button', { name: 'Pay', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Payment received' })).toBeVisible();
  const text = await page.getByRole('main').innerText();
  const number = /\d{6}-\d{6}/.exec(text)![0];

  // Nobody has to confirm an order that is paid.
  await employee.openOrder(number);
  await expect(employee.page.getByRole('region', { name: 'Payment' })).toContainText('Paid');
  await expect(employee.page.getByRole('button', { name: 'Start preparing' })).toBeVisible();
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 2 });
});
