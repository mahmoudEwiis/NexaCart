import { deliverOrder, expect, test, uniqueName } from './store';

test('an employee decides about many reviews at once', async ({ customer, employee }) => {
  const { product } = await deliverOrder(customer, employee);
  const comment = `Soft ${uniqueName()}`;
  await customer.review(product, 4, comment);

  const { page } = employee;
  const row = page.getByRole('listitem').filter({ hasText: comment });
  const everybody = page.getByRole('checkbox', { name: /Choose all|Chosen/ });
  // Only this one, as other tests write reviews too.
  await page.goto(`/admin/reviews?search=${encodeURIComponent(comment)}`);
  await expect(row).toContainText('Waiting for approval');

  await test.step('publishes them', async () => {
    await everybody.check();
    await page.getByRole('button', { name: 'Publish chosen' }).click();
    await expect(row).toHaveCount(0);
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
    await customer.page.goto(`/products/${await employee.slugOf(product)}#reviews`);
    await expect(customer.page.getByText(comment).first()).toBeVisible();
  });

  await test.step('takes them out again', async () => {
    await page.getByRole('link', { name: 'Published' }).click();
    await row.getByRole('checkbox').check();
    await page.getByRole('button', { name: 'Reject chosen' }).click();
    const reason = page.getByRole('dialog').getByRole('textbox');
    await expect(reason).toBeFocused();
    await reason.fill('Not about the product');
    await page.getByRole('dialog').getByRole('button', { name: 'Hide from the store' }).click();
    await expect(row).toHaveCount(0);
    await page.getByRole('link', { name: 'Rejected' }).click();
    await expect(row).toContainText('Not about the product');
  });
});
