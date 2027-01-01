import { PRICE, DELIVERY, deliverOrder, expect, test } from './store';

test('an employee sees what the store earned, and goes from a day to its orders', async ({
  customer,
  employee,
}) => {
  await deliverOrder(customer, employee);
  await employee.do('Record the cash');
  const { page } = employee;
  await page.addInitScript(() => {
    window.print = () => document.documentElement.setAttribute('data-printed', '');
  });
  await page.goto('/admin/reports');
  await expect(page.getByRole('heading', { name: 'Revenue per day' })).toBeVisible();
  await expect(page.getByRole('row')).toHaveCount(22);

  await test.step('chooses a ready period', async () => {
    await page.getByRole('link', { name: 'Last 7 days' }).click();
    await expect(page).toHaveURL(/period=week/);
    // The titles, the days and the totals.
    await expect(page.getByRole('row')).toHaveCount(9);
    const revenue = page.getByRole('listitem').filter({ hasText: 'Revenue' });
    const amount = Number((await revenue.innerText()).match(/[\d,]+(\.\d+)?/)![0].replace(',', ''));
    expect(amount).toBeGreaterThanOrEqual(PRICE + DELIVERY);
  });

  await test.step('chooses days', async () => {
    await page.getByRole('button', { name: 'Choose the days' }).click();
    const from = page.getByRole('combobox', { name: 'From' });
    // The field only listens to what comes after a key.
    await from.clear();
    const day = new Date(Date.now() - 40 * 86_400_000).toISOString().slice(0, 10);
    await from.pressSequentially(day.split('-').reverse().join('/'));
    await from.press('Tab');
    await page.getByRole('button', { name: 'Show report' }).click();
    await expect(page).toHaveURL(new RegExp(`from=${day}`));
    await expect(page).not.toHaveURL(/period=/);
  });

  await test.step('prints it', async () => {
    await page.getByRole('button', { name: 'Print' }).click();
    await expect(page.locator('html')).toHaveAttribute('data-printed', '');
  });

  await test.step('goes on to the orders of a day', async () => {
    await page.goto('/admin/reports');
    await page.getByRole('link', { name: 'Orders of the day' }).first().click();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Orders');
    await expect(page.getByText(/Orders found: [1-9]/)).toBeVisible();
  });
});
