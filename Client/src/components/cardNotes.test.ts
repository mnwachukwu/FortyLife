import { aCard, aFace } from '../../jest/card.ts'
import { describeCard, formatColors, mayCommand } from './cardNotes.ts'

describe('formatColors', () => {
    it('says Colorless rather than nothing', () => {
        expect(formatColors([])).toBe('Colorless')
    })

    it('joins two with and, no comma', () => {
        expect(formatColors(['W', 'U'])).toBe('White and Blue')
    })

    // The Oxford comma, as the rest of this fleet writes it.
    it('joins three with a comma before the and', () => {
        expect(formatColors(['W', 'U', 'B'])).toBe('White, Blue, and Black')
    })

    it('passes an unknown code through rather than dropping it', () => {
        expect(formatColors(['W', 'Z'])).toBe('White and Z')
    })
})

describe('describeCard', () => {
    /*
     * ⚠ Both terms, current first. Wizards renamed CMC to mana value in 2021 and plenty of players
     * still say CMC, so the note carries "mana value (converted mana cost)".
     */
    it('names the mana value and keeps the old term in parentheses', () => {
        expect(describeCard(aCard({ cmc: 3 })).text).toContain(
            "This card's mana value (converted mana cost) is 3",
        )
    })

    // The old view did ToString().Replace(".0", ""); String() already does that.
    it('prints a whole mana value without a fraction', () => {
        expect(describeCard(aCard({ cmc: 3 })).text).toContain('is 3,')
    })

    it('prints a zero mana value as 0 rather than omitting it', () => {
        expect(describeCard(aCard({ cmc: 0 })).text).toContain('is 0,')
    })

    it('says Color for one and Colors for several', () => {
        expect(describeCard(aCard({ colors: ['U'] })).text).toContain('its Color is Blue')
        expect(describeCard(aCard({ colors: ['W', 'U'] })).text).toContain(
            'its Colors are White and Blue',
        )
    })

    it('says a colourless card is Colorless', () => {
        expect(describeCard(aCard({ colors: [] })).text).toContain('it is Colorless')
    })

    // ⚠ Scryfall leaves the top-level colors empty on a double-faced card; the colours are on the
    // faces. Without this the note would call every transforming card colourless.
    it('takes a double-faced card’s colours from its faces', () => {
        const card = aCard({
            colors: [],
            faces: [aFace({ colors: ['R'] }), aFace({ colors: ['G'] })],
        })

        expect(describeCard(card).text).toContain('its Colors are Red and Green')
    })

    it('reports the colour identity separately, since it is a different question', () => {
        const card = aCard({ colors: ['U'], colorIdentity: ['U', 'B'] })

        expect(describeCard(card).text).toContain('its Color Identity is Blue and Black')
    })

    it('carries the reserved-list flag through', () => {
        expect(describeCard(aCard({ reserved: true })).reserved).toBe(true)
        expect(describeCard(aCard({ reserved: false })).reserved).toBe(false)
    })
})

const legendary = (over = {}) =>
    aCard({ typeLine: 'Legendary Creature — Human Wizard', ...over })

describe('mayCommand', () => {
    it('accepts a legendary creature', () => {
        expect(mayCommand(legendary())).toBe(true)
    })

    it('refuses a legendary that is not a creature', () => {
        expect(mayCommand(aCard({ typeLine: 'Legendary Artifact' }))).toBe(false)
    })

    it('refuses an ordinary creature', () => {
        expect(mayCommand(aCard({ typeLine: 'Creature — Human' }))).toBe(false)
    })

    // Planeswalkers that say so, and the Un-set cards, lead decks without being legendary creatures.
    it('accepts anything whose text says it can be your commander', () => {
        const card = aCard({
            typeLine: 'Legendary Planeswalker — Freyalise',
            oracleText: 'Freyalise, Llanowar\u2019s Fury can be your commander.',
        })

        expect(mayCommand(card)).toBe(true)
    })

    it('refuses a banned commander even when it is a legendary creature', () => {
        expect(mayCommand(legendary({ legalities: { commander: 'banned' } }))).toBe(false)
    })

    // ⚠ A legendary creature on the back face still commands — Scryfall puts the type line there.
    it('reads the faces as well as the top level', () => {
        const card = aCard({
            typeLine: 'Enchantment // Enchantment Creature',
            faces: [aFace({ typeLine: 'Enchantment' }), aFace({ typeLine: 'Legendary Creature — God' })],
        })

        expect(mayCommand(card)).toBe(true)
    })
})
