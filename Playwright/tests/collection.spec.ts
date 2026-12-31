import { anAddress, expect, seedCard, signUpAndIn, test } from './fixtures'

// The app's own purpose: find a card, make a collection, and put cards in it by pasting a list.

test('a card that was seeded can be found and opened', async ({ page }) => {
    await seedCard(page.request, 'Lightning Bolt')

    await page.goto('/cards')
    await page.getByLabel('Search').fill('Lightning Bolt')
    await page.getByRole('button', { name: 'Search' }).click()

    // The results list carries no accessible name; the pager is what holds aria-label="Results".
    const results = page.locator('ul.results')

    await expect(results.getByText('Lightning Bolt')).toBeVisible()

    await results.getByRole('link').first().click()

    await expect(page).toHaveURL(/\/cards\/[0-9a-f-]{36}/)
    await expect(page.getByText('Lightning Bolt').first()).toBeVisible()
})

test('a search that matches nothing reports a count of zero', async ({ page }) => {
    await page.goto('/cards')
    await page.getByLabel('Search').fill('NoSuchCardExistsAnywhere')
    await page.getByRole('button', { name: 'Search' }).click()

    await expect(page.getByText('0 cards')).toBeVisible()
    await expect(page.locator('ul.results li')).toHaveCount(0)
})

test('a collection is created, and a pasted list puts cards in it', async ({ page }) => {
    await seedCard(page.request, 'Sol Ring')
    await seedCard(page.request, 'Counterspell')

    await signUpAndIn(page, anAddress('collector'))

    await page.goto('/collections')
    await page.getByLabel('New collection').fill('Trade binder')
    await page.getByRole('button', { name: 'Create' }).click()

    await expect(page.getByRole('heading', { name: 'Trade binder' })).toBeVisible()

    // The format the help page documents: a count, a name, and optional markers. A bare count is
    // what Arena and Magic Online export, and resolving it is the thing worth proving end to end.
    await page.getByLabel('Card list').fill('4 Sol Ring\n2x Counterspell *F*')

    // Two steps: the list is checked first, then saved once the rows are known.
    await page.getByRole('button', { name: 'Check against Scryfall' }).click()

    await page.getByRole('button', { name: /^Save \d+ rows$/ }).click()

    await expect(page.getByText('Sol Ring').first()).toBeVisible()
    await expect(page.getByText('Counterspell').first()).toBeVisible()
})
