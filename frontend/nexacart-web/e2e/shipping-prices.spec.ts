import { expect, test } from './store';

// Far from Cairo, which the other tests deliver to.
test('an employee opens governorates, and gives their zone one price', async ({ employee }) => {
  const { page } = employee;
  await page.goto('/admin/settings/shipping');
  const zone = page.getByRole('group', { name: 'The Canal and Sinai' });
  const priceOf = (name: string) => zone.getByRole('textbox', { name: `Delivery price: ${name}` });
  const saved = page.getByRole('alert').getByText('Saved.').last();
  const count = page.locator('.bar');

  await test.step('opens two of them', async () => {
    await zone.getByRole('switch', { name: 'Port Said' }).click();
    await priceOf('Port Said').fill('70');
    await zone.getByRole('switch', { name: 'Suez' }).click();
    await expect(priceOf('Suez')).toHaveValue('70');
    await expect(count).toContainText('Unsaved changes: 2');
    await page.getByRole('button', { name: 'Save the prices' }).click();
    await expect(saved).toBeVisible();
    await expect(count).toBeHidden();
  });

  await test.step('changes the whole zone', async () => {
    await priceOf('Port Said').fill('75');
    await zone.getByRole('button', { name: 'One price for the zone' }).click();
    await expect(priceOf('Suez')).toHaveValue('75');
    // The message of the first time is still there, but not on top of the button.
    await expect(saved).toBeVisible();
    await page.getByRole('button', { name: 'Save the prices' }).click({ timeout: 2000 });
    await expect(count).toBeHidden();
    await page.reload();
    await expect(priceOf('Suez')).toHaveValue('75');
  });

  await test.step('closes them again', async () => {
    for (const name of ['Port Said', 'Suez']) {
      await zone.getByRole('switch', { name }).click();
    }
    await expect(zone.getByText('No delivery')).toHaveCount(5);
    await page.getByRole('button', { name: 'Save the prices' }).click();
    await expect(count).toBeHidden();
    const rates = await employee.api.send<{ governorate: { id: number }; price: number | null }[]>(
      'GET',
      'admin/shipping-rates',
    );
    expect(rates.find(({ governorate }) => governorate.id === 14)!.price).toBeNull();
  });
});
