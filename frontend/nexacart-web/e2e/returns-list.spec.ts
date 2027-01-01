import { PRICE, deliverOrder, expect, test } from './store';

test('an employee takes a return back from the list, and gives the money', async ({
  customer,
  employee,
}) => {
  const { product, orderId } = await deliverOrder(customer, employee);
  await employee.do('Record the cash');
  await customer.askForReturn(orderId);

  const { page } = employee;
  const dialog = page.getByRole('dialog');
  const row = page.getByRole('row').filter({ hasText: product.name });
  const tab = (name: string) => page.getByRole('link', { name });
  await page.goto('/admin/returns?status=Requested');

  await test.step('approves it', async () => {
    await row.getByRole('button', { name: 'Approve' }).click();
    // The dialog takes the focus when it is open.
    await expect(dialog.getByRole('textbox')).toBeFocused();
    await dialog.getByRole('button', { name: 'Approve the return' }).click();
    await expect(row).toHaveCount(0);
    await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
  });

  await test.step('receives it, good enough to sell again', async () => {
    await tab('On their way to us').click();
    await row.getByRole('button', { name: 'Receive' }).click();
    await expect(dialog.getByRole('spinbutton')).toHaveValue('1');
    await dialog.getByRole('button', { name: 'Receive the items' }).click();
    await expect(row).toHaveCount(0);
    expect(await employee.stockOf(product)).toEqual({ onHand: 4, reserved: 0 });
  });

  await test.step('gives the money back', async () => {
    await tab('Refund due').click();
    await row.getByRole('button', { name: 'Give money back' }).click();
    await expect(dialog.getByLabel('Amount')).toHaveValue(String(PRICE));
    await dialog.getByLabel('Reason').fill('Returned');
    await dialog.getByRole('button', { name: 'Give money back' }).click();
    await expect(row).toHaveCount(0);
    await tab('Finished').click();
    await expect(row).toContainText('Refunded');
  });
});
