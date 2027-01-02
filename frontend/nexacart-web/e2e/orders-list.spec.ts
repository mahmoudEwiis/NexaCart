import { deliverOrder, expect, test } from './store';

test('an employee moves an order on without leaving the list', async ({ customer, employee }) => {
  const product = await employee.addProduct();
  await customer.addToCart(product, 1);
  await customer.page.getByRole('link', { name: 'Checkout' }).click();
  const number = await customer.placeOrder();

  const { page } = employee;
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto(`/admin/orders?status=ToConfirm&search=${number}`);
  const row = page.getByRole('row').filter({ hasText: number });
  const dialog = page.getByRole('dialog');
  // The dialog takes the focus when it is open.
  const note = dialog.getByLabel('Note');
  const more = row.getByRole('button', { name: 'More actions' });

  await test.step('from one tab to the next', async () => {
    await row.getByRole('button', { name: 'Confirm' }).click();
    await expect(note).toBeFocused();
    await dialog.getByRole('button', { name: 'Confirm the order' }).click();
    await expect(page.getByRole('alert').getByText(`Order ${number} was saved.`)).toBeVisible();
    await expect(row).toHaveCount(0);
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    await page.getByRole('link', { name: 'To prepare 1' }).click();
    await expect(row.getByRole('button', { name: 'Start preparing' })).toBeVisible();
  });

  await test.step('and in the list of all orders, where the row stays', async () => {
    await page.getByRole('link', { name: 'All', exact: true }).click();
    await row.getByRole('button', { name: 'Start preparing' }).click();
    await expect(note).toBeFocused();
    await dialog.getByRole('button', { name: 'Start preparing' }).click();
    await expect(row.getByRole('link', { name: number })).toBeFocused();
    await row.getByRole('button', { name: 'Ship' }).click();
    await dialog.getByLabel('Who delivers it').fill('Fast Delivery');
    await dialog.getByRole('button', { name: 'Ship the order' }).click();
    await expect(row).toContainText('On its way');
  });

  await test.step('with the rest in the menu', async () => {
    await more.click();
    await expect(page.getByRole('menu')).toBeFocused();
    await page.getByRole('menuitem', { name: "Copy the customer's number" }).click();
    await expect(page.getByRole('menu')).toBeHidden();
    expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(/^01\d{9}$/);

    await more.click();
    await expect(page.getByRole('menu')).toBeFocused();
    await page.getByRole('menuitem', { name: 'Mark as returned' }).click();
    await dialog.getByLabel('Reason').fill('Nobody was there');
    await dialog.getByRole('button', { name: 'Mark as returned' }).click();
    await expect(row).toContainText('Returned');
  });
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 0 });
});

test('the cash of a delivered order is recorded in the list', async ({ customer, employee }) => {
  await deliverOrder(customer, employee);
  const { page } = employee;
  const number = /\d{6}-\d{6}/.exec(await page.getByRole('heading', { level: 1 }).innerText())![0];
  await page.goto(`/admin/orders?search=${number}`);
  const row = page.getByRole('row').filter({ hasText: number });

  await row.getByRole('button', { name: 'Record the cash' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Record the cash' }).click();

  await expect(dialog).toBeHidden();
  await expect(row).toContainText('Paid');
  await expect(row.getByRole('button', { name: 'Record the cash' })).toHaveCount(0);
});
