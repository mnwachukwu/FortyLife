import { expect, test as base, type Page, type APIRequestContext } from '@playwright/test'

const API = 'http://localhost:6215'

/**
 * A stand-in for hCaptcha's script.
 *
 * A captcha is one of the few things a Playwright run fakes, and here it has to be: the real script
 * comes from js.hcaptcha.com, which a run must not depend on. The E2E host sets HCaptcha:Bypass, so
 * the token's value is never checked. Turn it off with `test.use({ stubCaptcha: false })`.
 */
const HCAPTCHA_STUB = `window.hcaptcha = window.hcaptcha ?? {
    render: () => 'stub-widget',
    execute: () => Promise.resolve({ response: 'stub-token' }),
    reset: () => {},
    remove: () => {},
};`

export const test = base.extend<{ stubCaptcha: boolean; captcha: void }>({
    stubCaptcha: [true, { option: true }],

    captcha: [
        async ({ page, stubCaptcha }, use) => {
            // ⚠ Defined before any page script runs, rather than by intercepting the script request:
            // the hook's loadScript returns early when window.hcaptcha is already there, so nothing
            // is ever fetched. Routing the request works only if the request is made at all.
            if (stubCaptcha) await page.addInitScript(HCAPTCHA_STUB)

            await use()
        },
        { auto: true },
    ],
})

export { expect }

/** A fresh address per call, so specs never collide in the one shared database. */
export function anAddress(prefix = 'player'): string {
    return `${prefix}-${Date.now()}-${Math.floor(Math.random() * 10_000)}@example.test`
}

export const PASSWORD = 'correct horse battery staple'

/**
 * Puts a card where the API can resolve it. ⚠ Scryfall is faked in the E2E host, so a search finds
 * nothing a spec has not seeded.
 */
export async function seedCard(
    request: APIRequestContext,
    name: string,
    setCode = 'lea',
): Promise<void> {
    const answer = await request.post(`${API}/e2e/cards`, { data: { name, setCode } })

    expect(answer.status()).toBe(204)
}

/** The code from the most recent message the API sent, as a person would read it in their inbox. */
export async function lastMailCode(request: APIRequestContext): Promise<string> {
    const answer = await request.get(`${API}/e2e/mail/code`)

    expect(answer.ok()).toBeTruthy()

    return ((await answer.json()) as { code: string }).code
}

/**
 * Fills and submits the register form, and waits for the page to say the mail is on its way.
 *
 * ⚠ Waiting on that heading is not decoration. Reading the mail code before the POST lands gives a
 * 404 and aborts the request mid-flight — the server logs a 499 and the cause looks like the API.
 */
export async function register(page: Page, email: string, displayName = 'Spec Player'): Promise<void> {
    await page.goto('/register')
    await page.getByLabel('Email address').fill(email)
    await page.getByLabel('Display name').fill(displayName)
    await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
    await page.getByLabel('Confirm password').fill(PASSWORD)
    await page.getByRole('button', { name: 'Register' }).click()

    await expect(page.getByRole('heading', { name: 'Check your email' })).toBeVisible()
}

/**
 * Follows the confirmation link, as a person would from their inbox.
 *
 * ⚠ Waits for the page to say it worked. The page confirms in an effect, so navigating away first
 * cancels the request in flight — the account stays unconfirmed and the next sign-in is refused with
 * "Confirm your email address before signing in", which reads like a different bug entirely.
 */
export async function confirm(page: Page): Promise<void> {
    const code = await lastMailCode(page.request)

    // The route reads `code` and nothing else, which is what the mailed link carries.
    await page.goto(`/confirm-email?code=${encodeURIComponent(code)}`)

    await expect(page.getByRole('heading', { name: 'Address confirmed' })).toBeVisible()
}

/** Signs in through the form and waits for the header to show the session. */
export async function signIn(page: Page, email: string): Promise<void> {
    await page.goto('/sign-in')
    await page.getByLabel('Email address').fill(email)
    await page.getByLabel('Password', { exact: true }).fill(PASSWORD)
    await page.getByRole('button', { name: 'Sign in' }).click()
}

/** Registers, confirms, and signs in — the state most specs start from. */
export async function signUpAndIn(page: Page, email: string): Promise<void> {
    await register(page, email)
    await confirm(page)
    await signIn(page, email)

    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()
}
