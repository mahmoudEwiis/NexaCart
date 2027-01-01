import { expect, test } from './store';

test('an employee hides a product from the list, and takes it back', async ({
  customer,
  employee,
}) => {
  const product = await employee.addProduct();
  const { page } = employee;
  const search = encodeURIComponent(product.name);
  const inStore = customer.page.getByRole('link', { name: product.name });
  await customer.page.goto(`/products?search=${search}`);
  await expect(inStore.first()).toBeVisible();

  await page.goto(`/admin/products?search=${search}&status=published`);
  const row = page.getByRole('row').filter({ hasText: product.name });
  await expect(row).toContainText('Running out');
  const hide = row.getByRole('button', { name: 'Hide from the store' });
  const show = row.getByRole('button', { name: 'Show in the store' });
  await hide.focus();
  await page.keyboard.press('Enter');
  await expect(show).toBeFocused();
  await expect(row).toContainText('Hidden');
  await customer.page.reload();
  await expect(customer.page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(inStore).toHaveCount(0);

  await page.getByRole('button', { name: 'Undo' }).click();
  await expect(hide).toBeFocused();
  await expect(row).toContainText('Published');
  await customer.page.reload();
  await expect(inStore.first()).toBeVisible();
});
