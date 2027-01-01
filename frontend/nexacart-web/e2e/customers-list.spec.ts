import { deliverOrder, expect, test } from './store';

test('an employee finds a customer, and stops and allows the account from the list', async ({
  customer,
  employee,
}) => {
  const { orderId } = await deliverOrder(customer, employee);
  await employee.do('Record the cash');
  const { customer: buyer } = await employee.api.send<{ customer: { id: string; email: string } }>(
    'GET',
    `admin/orders/${orderId}`,
  );

  const { page } = employee;
  const row = page.getByRole('row').filter({ hasText: buyer.email });
  const menu = row.getByRole('button', { name: 'More actions' });
  const choose = async (name: string) => {
    await menu.click();
    // The menu takes the focus when it is open.
    await expect(page.getByRole('menu')).toBeFocused();
    await page.getByRole('menuitem', { name }).click();
  };
  await page.goto('/admin/customers');
  await page.getByRole('textbox', { name: 'Name, email or phone' }).fill(buyer.email);
  await page.keyboard.press('Enter');
  await expect(row).toContainText('Today');
  await expect(page).toHaveURL(/search=/);

  await test.step('deactivates it with a reason', async () => {
    await choose('Deactivate the account');
    const reason = page.getByRole('dialog').getByRole('textbox');
    await expect(reason).toBeFocused();
    await reason.fill('Refuses every order');
    await page.getByRole('dialog').getByRole('button', { name: 'Deactivate the account' }).click();
    await expect(row).toContainText('Deactivated');
    await expect(menu).toBeFocused();
    await page.getByRole('link', { name: 'Deactivated' }).click();
    await expect(row).toBeVisible();
  });

  await test.step('activates it again', async () => {
    await choose('Activate the account');
    await expect(row).toContainText('Active');
    await page.getByRole('link', { name: 'Active', exact: false }).first().click();
    await expect(row).toBeVisible();
  });

  await test.step('goes on to the orders', async () => {
    await row.getByRole('link', { name: 'All orders of the customer' }).click();
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Orders');
    await expect(page.getByText('Orders found: 1')).toBeVisible();
  });
});
