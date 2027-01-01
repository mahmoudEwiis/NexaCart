import { expect, test } from './store';

test('a manager changes what an employee does, and finds it in the activity log', async ({
  employee,
}) => {
  const omar = await employee.invite('OrderManager');
  const { id } = await employee.api.send<{ id: string }>('GET', 'auth/me');

  const { page } = employee;
  const row = page.getByRole('row').filter({ hasText: omar.email });
  const menu = row.getByRole('button', { name: 'More actions' });
  const choose = async (name: string) => {
    await menu.click();
    // The menu takes the focus when it is open.
    await expect(page.getByRole('menu')).toBeFocused();
    await page.getByRole('menuitem', { name }).click();
  };
  await page.goto(`/admin/users?search=${omar.email}`);
  await expect(row).toContainText('Invited');

  await test.step('invites again', async () => {
    await row.getByRole('button', { name: 'Invite again' }).click();
    await expect(page.getByText(`The invitation is on its way to ${omar.fullName}`)).toBeVisible();
  });

  await test.step('changes the roles', async () => {
    await choose('Change the roles');
    const dialog = page.getByRole('dialog');
    await expect(dialog.getByRole('checkbox', { name: 'Order manager' })).toBeChecked();
    await dialog.getByRole('checkbox', { name: 'Product manager' }).check();
    await dialog.getByRole('checkbox', { name: 'Order manager' }).uncheck();
    await dialog.getByRole('button', { name: 'Save the roles' }).click();
    await expect(row).toContainText('Product manager');
    await expect(row).not.toContainText('Order manager');
    await expect(menu).toBeFocused();
  });

  await test.step('deactivates and activates', async () => {
    await choose('Deactivate the account');
    const reason = page.getByRole('dialog').getByRole('textbox');
    await expect(reason).toBeFocused();
    await reason.fill('Never came');
    await page.getByRole('dialog').getByRole('button', { name: 'Deactivate the account' }).click();
    await expect(row).toContainText('Deactivated');
    await row.getByRole('button', { name: 'Activate' }).click();
    await expect(row).toContainText('Invited');
    await expect(row.getByRole('button', { name: 'Invite again' })).toBeFocused();
  });

  await test.step('finds it in the log', async () => {
    await page.goto(`/admin/users/${id}/activity`);
    const entries = page.getByRole('listitem').filter({ hasText: omar.fullName });
    await expect(entries.filter({ hasText: 'Never came' })).toBeVisible();
    await expect(entries.filter({ hasText: 'Added: Product manager' })).toBeVisible();
  });
});

test('a role is copied, and the copy is deleted from the list', async ({ employee }) => {
  const { page } = employee;
  const row = page.getByRole('row').filter({ hasText: 'Copy of Order manager' });
  const choose = async (of: typeof row, name: string) => {
    await of.getByRole('button', { name: 'More actions' }).click();
    await expect(page.getByRole('menu')).toBeFocused();
    await page.getByRole('menuitem', { name }).click();
  };
  await page.goto('/admin/roles');
  await choose(page.getByRole('row').filter({ hasText: 'Order manager' }).first(), 'Make a copy');
  await expect(page.getByLabel('Name of the role')).toHaveValue('Copy of Order manager');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(row).toContainText('Added role');

  await choose(row, 'Delete the role');
  await page.getByRole('alertdialog').getByRole('button', { name: 'Delete' }).click();
  await expect(row).toHaveCount(0);
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
});
