import { Customer, DELIVERY, PRICE, expect, newAccount, test } from './store';

test('a visitor orders with cash, and the store delivers it', async ({ page, employee }) => {
  const product = await employee.addProduct();
  const visitor = new Customer(page);

  await test.step('chooses a product without an account', async () => {
    await visitor.addToCart(product, 2);
    await expect(page.getByRole('main')).toContainText(`EGP ${2 * PRICE}`);
  });

  await test.step('creates an account on the way to the checkout', async () => {
    await page.getByRole('link', { name: 'Checkout' }).click();
    await page.getByRole('main').getByRole('link', { name: 'Create account' }).click();
    const account = newAccount();
    await page.getByLabel('Full name').fill(account.fullName);
    await page.getByLabel('Email').fill(account.email);
    await page.getByLabel('Mobile number').fill(account.phoneNumber);
    await page.getByRole('textbox', { name: 'Password' }).fill(account.password);
    await page.getByRole('button', { name: 'Create account' }).click();
  });

  const number = await test.step('gives an address and places the order', async () => {
    await expect(page.getByRole('heading', { name: 'Checkout' })).toBeVisible();
    await page.getByLabel("Recipient's name").fill('Sara Ali');
    await page.getByLabel('Mobile number').fill('01012345678');
    await page.getByRole('combobox', { name: 'Governorate' }).click();
    await page.getByRole('option', { name: 'Cairo', exact: true }).click();
    await page.getByLabel('City or district').fill('Nasr City');
    await page.getByLabel('Street').fill('Makram Ebeid');
    await page.getByLabel('Building number').fill('12');
    await page.getByRole('button', { name: 'Save address' }).click();
    await expect(page.getByRole('region', { name: 'Your order' })).toContainText(
      `EGP ${2 * PRICE + DELIVERY}`,
    );
    return visitor.placeOrder();
  });
  expect(await employee.stockOf(product)).toEqual({ onHand: 5, reserved: 2 });

  await test.step('the store sends it and gets the money', async () => {
    await employee.openOrder(number);
    await employee.do('Confirm the order');
    await employee.do('Start preparing');
    await employee.do('Ship the order', {
      'Who delivers it': 'Fast Delivery',
      'Tracking number': 'TRACK-1',
    });
    await employee.do('Mark as delivered');
    await expect(employee.page.getByText('Cash to collect')).toBeVisible();
    await employee.do('Record the cash');
    await expect(employee.page.getByText('Cash to collect')).toBeHidden();
    await expect(employee.page.getByRole('region', { name: 'Payment' })).toContainText('Paid');
  });
  expect(await employee.stockOf(product)).toEqual({ onHand: 3, reserved: 0 });

  await test.step('the customer follows it', async () => {
    await page.getByRole('link', { name: 'View the order' }).click();
    await expect(page.getByRole('heading', { level: 1 })).toContainText(number);
    await expect(page.getByRole('region', { name: 'Shipment' })).toContainText('TRACK-1');
    await expect(page.getByRole('region', { name: 'Progress' }).getByRole('listitem')).toHaveCount(
      5,
    );
    await expect(page.getByRole('button', { name: 'Cancel the order' })).toHaveCount(0);

    await page.goto('/account/notifications');
    await expect(page.getByText(`Your order ${number} was delivered`)).toBeVisible();
  });
});
