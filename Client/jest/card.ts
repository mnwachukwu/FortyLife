import type { Card, CardFace } from '../src/api.ts'

/** A card with every field set to something harmless, for a test to override the few it cares about. */
export function aCard(over: Partial<Card> = {}): Card {
    return {
        scryfallId: '00000000-0000-0000-0000-000000000001',
        name: 'Test Card',
        setCode: 'tst',
        setName: 'Testing',
        collectorNumber: '1',
        rarity: 'common',
        manaCost: '{1}{U}',
        cmc: 2,
        typeLine: 'Instant',
        oracleText: 'Draw a card.',
        colors: ['U'],
        colorIdentity: ['U'],
        legalities: { commander: 'legal' },
        faces: [],
        images: null,
        tcgPlayerId: null,
        releasedAt: null,
        flavorText: '',
        power: null,
        toughness: null,
        loyalty: null,
        artist: null,
        reserved: false,
        isDoubleFaced: false,
        purchaseUri: null,
        ...over,
    }
}

/** One face of a double-faced card. */
export function aFace(over: Partial<CardFace> = {}): CardFace {
    return {
        name: 'Front',
        manaCost: '{1}{U}',
        typeLine: 'Creature — Human',
        oracleText: '',
        colors: ['U'],
        flavorText: '',
        power: null,
        toughness: null,
        loyalty: null,
        artist: null,
        images: null,
        ...over,
    }
}
