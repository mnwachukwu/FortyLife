import { expect, test } from './fixtures'

// 360px, the narrow end of what real phones report. The whole point is that the nav has collapsed:
// a row of links keeps fitting as it wraps, so nothing looks broken while it quietly becomes a
// four-line block of text above the content.

test('the nav is behind a hamburger and opens', async ({ page }) => {
    await page.goto('/')

    const toggle = page.getByRole('button', { name: /open menu/i })

    await expect(toggle).toBeVisible()

    // Collapsed means hidden, not merely wrapped.
    await expect(page.getByRole('navigation', { name: 'Main' })).toBeHidden()

    await toggle.click()

    await expect(page.getByRole('navigation', { name: 'Main' })).toBeVisible()
    await expect(page.getByRole('button', { name: /close menu/i })).toBeVisible()
})

test('choosing a destination closes the menu behind it', async ({ page }) => {
    await page.goto('/')
    await page.getByRole('button', { name: /open menu/i }).click()

    await page.getByRole('navigation', { name: 'Main' }).getByRole('link', { name: 'Cards' }).click()

    // ⚠ A client-side navigation does not reload the page, so without the effect that clears it the
    // menu would sit open on top of the page it just went to.
    await expect(page.getByRole('navigation', { name: 'Main' })).toBeHidden()
    await expect(page).toHaveURL(/\/cards/)
})

test('no page scrolls sideways at 360px', async ({ page }) => {
    for (const path of ['/', '/cards', '/help', '/about', '/sign-in']) {
        await page.goto(path)

        const overflow = await page.evaluate(
            () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
        )

        expect(overflow, `${path} overflows by ${overflow}px`).toBeLessThanOrEqual(1)
    }
})
