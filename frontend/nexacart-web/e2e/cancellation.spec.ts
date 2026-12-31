import { expect, test } from './store';

test('a customer cancels an order that waits for confirmation', async ({ customer, employee }) => {
  const product = await employee.addProduct();
  const { page } = customer;
  await customer.addToCart(product, 3);
  await page.getByRole('link', { name: 'Checkout' }).click();
  const number = await customer.placeOrder();
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 3 });

  await page.getByRole('link', { name: 'View the order' }).click();
  await page.getByRole('button', { name: 'Cancel the order' }).click();
  // Changing one's mind keeps the order.
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Keep it' }).click();
  await expect(dialog).toBeHidden();
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 3 });

  await page.getByRole('button', { name: 'Cancel the order' }).click();
  await dialog.getByLabel('Reason').fill('Ordered by mistake');
  await dialog.getByRole('button', { name: 'Cancel the order' }).click();
  await expect(page.getByText('Your order was cancelled.')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Cancel the order' })).toHaveCount(0);
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 0 });

  await employee.openOrder(number);
  await expect(employee.page.getByRole('region', { name: 'Progress' })).toContainText(
    'Ordered by mistake',
  );
  await expect(employee.page.getByRole('button', { name: 'Confirm the order' })).toHaveCount(0);
});

test('the store cancels an order that it already confirmed', async ({ customer, employee }) => {
  const product = await employee.addProduct();
  const { page } = customer;
  await customer.addToCart(product, 1);
  await page.getByRole('link', { name: 'Checkout' }).click();
  const number = await customer.placeOrder();

  await employee.openOrder(number);
  await employee.do('Confirm the order');
  await employee.do('Cancel the order', { Reason: 'Damaged in the store' });
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 0 });

  await page.goto('/account/notifications');
  await page.getByRole('link', { name: `Your order ${number} was cancelled` }).click();
  await expect(page.getByRole('heading', { level: 1 })).toContainText(number);
  await expect(page.getByRole('region', { name: 'Progress' })).toContainText('Cancelled');
  // The reason is only for employees.
  await expect(page.getByText('Damaged in the store')).toHaveCount(0);
});
