import { expect, test } from '@playwright/test';

// One of the employees, offices and rooms of the dev seeder; the password is the one the smoke app host gives it.
const employee = { email: 'jean-luc.picard@obexlabs.com', password: 'Test1234!' };
const office = 'Nürnberg';
const room = 'Enterprise';

test('an employee signs in, books a place and finds it under their reservations', async ({
  page,
}) => {
  await test.step('sign in through the gateway and Keycloak', async () => {
    await page.goto('/');
    await page.getByRole('banner').getByRole('link', { name: 'Sign in' }).click();
    await page.locator('#username').fill(employee.email);
    await page.locator('#password').fill(employee.password);
    await page.locator('#kc-login').click();
    await expect(page.getByRole('navigation', { name: 'Main navigation' })).toBeVisible();
  });

  const date = await test.step('book a place', async () => {
    await page.getByRole('link', { name: 'Reserve a place' }).first().click();
    await page.getByRole('radio', { name: office }).click();
    // The last day offered stays bookable when the test runs across midnight; the first one does not.
    await page.getByRole('radiogroup', { name: 'Day' }).getByRole('radio').last().click();
    await page.getByRole('button', { name: room }).click();
    await page.getByRole('button', { name: 'Reserve', exact: true }).click();
    const confirmation = page.getByText(`Reserved ${room} for `);
    await expect(confirmation).toBeVisible();
    return (await confirmation.innerText()).split(' for ')[1].trim().replace(/\.$/, '');
  });

  await test.step('find it under my reservations', async () => {
    await page.getByRole('link', { name: 'My reservations' }).click();
    const reservation = page.getByRole('listitem').filter({ hasText: date });
    await expect(reservation).toContainText(office);
    await expect(reservation).toContainText(room);
  });
});
