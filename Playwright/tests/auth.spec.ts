import { anAddress, confirm, expect, register, signIn, test } from './fixtures'

// Registration, confirmation, and sign-in, through the pages a person uses. The confirmation code is
// read back from the API rather than from a real inbox; everything else is the real application.

// Guards the fixture itself: every other spec here depends on the captcha being stood in for, and a
// broken stub shows up as a register button stuck on "Registering…" rather than as anything obvious.
test('the captcha stub is installed, so nothing reaches hCaptcha', async ({ page }) => {
    await page.goto('/register')

    const kind = await page.evaluate(
        () => typeof (window as unknown as { hcaptcha?: { execute?: unknown } }).hcaptcha?.execute,
    )

    expect(kind).toBe('function')
})

test('a new player registers, confirms, and signs in', async ({ page }) => {
    const email = anAddress()

    await register(page, email)
    await confirm(page)

    await expect(page.getByText(/confirmed/i).first()).toBeVisible()

    await signIn(page, email)

    // The header carries the display name once the session is real.
    await expect(page.getByRole('link', { name: 'Spec Player' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()
})

test('an unconfirmed account cannot sign in', async ({ page }) => {
    const email = anAddress('unconfirmed')

    await register(page, email, 'Not Confirmed')
    await signIn(page, email)

    await expect(page.getByRole('button', { name: 'Sign out' })).toBeHidden()
    await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()
})

test('a wrong password is refused', async ({ page }) => {
    const email = anAddress('wrongpass')

    await register(page, email)
    await confirm(page)

    await page.goto('/sign-in')
    await page.getByLabel('Email address').fill(email)
    await page.getByLabel('Password', { exact: true }).fill('not the password')
    await page.getByRole('button', { name: 'Sign in' }).click()

    await expect(page.getByRole('button', { name: 'Sign out' })).toBeHidden()
})

test('signing out returns the header to a signed-out visitor', async ({ page }) => {
    const email = anAddress('leaver')

    await register(page, email, 'Leaver')
    await confirm(page)
    await signIn(page, email)

    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()

    await page.getByRole('button', { name: 'Sign out' }).click()

    await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Sign out' })).toBeHidden()
})
