import { render, screen, waitFor } from '@testing-library/react'
import { aCard, aFace } from '../../jest/card.ts'
import { Cards } from './Cards.tsx'

// ⚠ jest.mock is hoisted above the imports, so the factory cannot close over one. requireActual
// inside it is how the rest of the fleet writes this.
jest.mock('react-router-dom', () => jest.requireActual('../../jest/router.tsx').reactRouterMock())
jest.mock('../api.ts', () => ({
    ...jest.requireActual('../api.ts'),
    searchCards: jest.fn(),
}))

const { resetRouter, routerState } = jest.requireActual('../../jest/router.tsx')
const { searchCards } = jest.requireMock('../api.ts') as { searchCards: jest.Mock }

beforeEach(() => {
    resetRouter()
    searchCards.mockReset()
})

/** One page of results, as the API returns it. */
const page = (...cards: ReturnType<typeof aCard>[]) => ({
    cards,
    page: 1,
    totalCards: cards.length,
    hasMore: false,
})

function searchFor(query: string) {
    routerState.search = new URLSearchParams({ q: query })
}

describe('the search results list', () => {
    it('shows a card’s mana cost', async () => {
        searchCards.mockResolvedValue(page(aCard({ name: 'Counterspell', manaCost: '{U}{U}' })))
        searchFor('counterspell')

        render(<Cards />)

        await screen.findByText('Counterspell')
        expect(document.querySelectorAll('.ms-u')).toHaveLength(2)
    })

    /*
     * 🔴 The bug this pins: Scryfall promotes only the combined name and type line onto a
     * double-faced card. `manaCost` stays empty and the real costs sit on the faces, so every
     * transforming card showed no cost at all in the results.
     */
    it('shows both faces’ costs for a double-faced card, whose top-level cost is empty', async () => {
        searchCards.mockResolvedValue(page(aCard({
            name: 'Delver of Secrets // Insectile Aberration',
            manaCost: '',
            colors: [],
            typeLine: 'Creature — Human Wizard // Creature — Human Insect',
            faces: [
                aFace({ name: 'Delver of Secrets', manaCost: '{U}', colors: ['U'] }),
                aFace({ name: 'Insectile Aberration', manaCost: '', colors: ['U'] }),
            ],
        })))
        searchFor('delver')

        render(<Cards />)

        await screen.findByText(/Delver of Secrets/)
        expect(document.querySelectorAll('.ms-u').length).toBeGreaterThan(0)
    })

    it('shows the type line, which the card grid had dropped', async () => {
        searchCards.mockResolvedValue(page(aCard({ typeLine: 'Legendary Creature — Dragon' })))
        searchFor('dragon')

        render(<Cards />)

        expect(await screen.findByText('Legendary Creature — Dragon')).toBeInTheDocument()
    })

    // The old table had both columns, and they answer different questions.
    it('draws a colour wheel for colours and another for colour identity', async () => {
        searchCards.mockResolvedValue(page(aCard({ colors: ['U'], colorIdentity: ['U', 'B'] })))
        searchFor('anything')

        render(<Cards />)

        await screen.findByText('Test Card')

        // ⚠ Scoped to .result-pies: ManaCost renders each symbol as role="img" too, so an
        // unscoped getAllByRole('img') picks up the cost glyphs as well.
        const wheels = [...document.querySelectorAll('.result-pies [role="img"]')]

        expect(wheels.map((one) => one.getAttribute('aria-label'))).toEqual([
            'Color: Blue',
            'Color identity: Blue and Black',
        ])
    })

    it('falls back to the first face’s colours when the top level is empty', async () => {
        searchCards.mockResolvedValue(page(aCard({
            colors: [],
            colorIdentity: ['R'],
            faces: [aFace({ colors: ['R'] })],
        })))
        searchFor('anything')

        render(<Cards />)

        await screen.findByText('Test Card')
        expect(document.querySelector('.result-pies [role="img"]')).toHaveAccessibleName('Color: Red')
    })

    it('asks the API for the query in the address', async () => {
        searchCards.mockResolvedValue(page())
        searchFor('t:goblin')

        render(<Cards />)

        await waitFor(() => {
            expect(searchCards).toHaveBeenCalledWith('t:goblin', 1, expect.anything())
        })
    })

    it('does not ask the API when there is no query', () => {
        render(<Cards />)

        expect(searchCards).not.toHaveBeenCalled()
    })
})
