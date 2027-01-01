import { expect, test, uniqueName } from './store';

test('an employee copies, pauses and deletes a coupon from the list', async ({ employee }) => {
  const { page, api } = employee;
  const code = `LIST-${uniqueName()}`.toUpperCase();
  await api.send('POST', 'admin/coupons', { code, discountType: 'FreeShipping' });
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.goto(`/admin/coupons?search=${code}`);
  const row = page.getByRole('row').filter({ hasText: code });

  await row.getByRole('button', { name: `Copy ${code}` }).click();
  expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(code);

  const turnOff = row.getByRole('button', { name: 'Turn off' });
  await turnOff.click();
  await expect(row).toContainText('Turned off');
  await expect(page.getByRole('link', { name: 'Turned off 1' })).toBeVisible();
  await page.getByRole('button', { name: 'Undo' }).click();
  await expect(turnOff).toBeFocused();

  // Only with the keyboard: the focus comes back to the row from the menu and from the question.
  const more = row.getByRole('button', { name: 'More actions' });
  await more.focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('menu')).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('menu')).toBeHidden();
  await expect(more).toBeFocused();
  for (const answer of ['Cancel', 'Delete']) {
    await page.keyboard.press('Enter');
    await expect(page.getByRole('menu')).toBeFocused();
    await page.keyboard.press('End');
    await page.keyboard.press('Enter');
    const question = page.getByRole('alertdialog');
    await expect(question).toContainText(code);
    // It takes the focus when it is open.
    await expect(question.getByRole('button', { name: 'Cancel' })).toBeFocused();
    await question.getByRole('button', { name: answer, exact: true }).click();
    await expect(question).toBeHidden();
    if (answer === 'Cancel') {
      await expect(more).toBeFocused();
    }
  }
  await expect(page.getByText('No coupons match.')).toBeVisible();
});
