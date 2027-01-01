import { expect, test } from './store';

test('an employee follows the stock of a product', async ({ customer, employee }) => {
  const product = await employee.addProduct();
  await customer.addToCart(product, 2);
  await customer.page.getByRole('link', { name: 'Checkout' }).click();
  const number = await customer.placeOrder();

  const { page } = employee;
  await page.goto(`/admin/products?search=${encodeURIComponent(product.name)}`);
  await page.getByRole('link', { name: product.name }).click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(product.name);
  const movements = page.getByRole('region', { name: 'Stock movements' });
  const rows = movements.getByRole('listitem');
  await expect(rows).toHaveCount(2);
  await expect(rows.first()).toContainText('Can be sold: 5 to 3');
  await expect(rows.first().getByRole('link', { name: number })).toBeVisible();
  await expect(rows.last()).toContainText('On hand: 0 to 5');

  // Choosing keeps the page where it is, with the keyboard too.
  const added = movements.getByRole('button', { name: 'Added', exact: true });
  await added.scrollIntoViewIfNeeded();
  const before = await page.evaluate(() => scrollY);
  await added.click();
  await expect(rows).toHaveCount(1);
  await expect(page).toHaveURL(/kind=Added/);
  await expect(added).toBeFocused();
  expect(await page.evaluate(() => scrollY)).toBe(before);

  const variants = page.getByRole('region', { name: 'Variants and prices' });
  await variants.getByRole('button', { name: 'Change the stock' }).last().click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Quantity').fill('4');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog).toBeHidden();
  await expect(rows).toHaveCount(2);
  await expect(rows.first()).toContainText('On hand: 5 to 9');

  // Going back leads to the list, not through every filter.
  await page.goBack();
  await expect(page).toHaveURL(/\/admin\/products\?search=/);
});
