/*
 * Deck statistics, and the two enums the deck API speaks.
 *
 * ⚠ `describeDeck` is a port of `FortyLife.Application.DeckAnalysis.Describe`, not a second design.
 * `fixtures/deck-statistics.json` at the repository root holds both to the same numbers, and a new
 * case goes there rather than into either suite alone.
 */

/**
 * Where a card sits in a deck.
 *
 * ⚠ Mirrors `FortyLife.Data.DeckZone` member for member and value for value. The ordinal crosses the
 * wire, so a reorder here and not there silently moves every card one zone over.
 */
export const DeckZone = {
    Main: 0,
    Sideboard: 1,
    Commander: 2,
    Maybeboard: 3,
} as const

export type DeckZone = (typeof DeckZone)[keyof typeof DeckZone]

/**
 * The formats a deck can be built for.
 *
 * ⚠ Mirrors `FortyLife.Data.DeckFormat` member for member and value for value. Commander is first
 * because Forty Life is a Commander site; this order is the product's.
 */
export const DeckFormat = {
    Commander: 0,
    DuelCommander: 1,
    Standard: 2,
    Modern: 3,
    Legacy: 4,
    Vintage: 5,
    Frontier: 6,
    Pauper: 7,
    Penny: 8,
    OldSchool: 9,
    Future: 10,
} as const

export type DeckFormat = (typeof DeckFormat)[keyof typeof DeckFormat]

/** The zones a deck shows, in the order the builder lays them out. */
export const ZONE_ORDER: readonly { zone: DeckZone; label: string }[] = [
    { zone: DeckZone.Commander, label: 'Commander' },
    { zone: DeckZone.Main, label: 'Main deck' },
    { zone: DeckZone.Sideboard, label: 'Sideboard' },
    { zone: DeckZone.Maybeboard, label: 'Maybeboard' },
]

/** Labels for the format picker, indexed by the enum's value. Commander first, as above. */
export const FORMAT_LABELS: readonly string[] = [
    'Commander',
    'Duel Commander',
    'Standard',
    'Modern',
    'Legacy',
    'Vintage',
    'Frontier',
    'Pauper',
    'Penny',
    'Old School',
    'Future',
]

export interface DeckCardFacts {
    count: number
    /** Scryfall's colors: W, U, B, R, G. */
    colors: readonly string[]
    typeLine: string
    cmc: number
}

export interface ColorShare {
    white: number
    blue: number
    black: number
    red: number
    green: number
}

export interface CardTypeShare {
    creature: number
    artifact: number
    enchantment: number
    instant: number
    sorcery: number
    planeswalker: number
    land: number
}

export interface CmcBucket {
    cmc: number
    count: number
}

export interface DeckStatistics {
    cardCount: number
    colors: ColorShare
    cardTypes: CardTypeShare
    averageCmc: number
    curve: CmcBucket[]
}

/**
 * Rounds half to even, as .NET's `Math.Round` does.
 *
 * ⚠ Not `Math.round`, which rounds half up: the two disagree on 0.5 and 2.5, and half-mana costs are
 * real — Un-set cards such as Little Girl cost {hw}. Getting this wrong puts a card in a different
 * column from the one the server's copy would.
 */
function roundHalfToEven(value: number): number {
    const floor = Math.floor(value)
    const remainder = value - floor

    if (remainder < 0.5) return floor
    if (remainder > 0.5) return floor + 1

    return floor % 2 === 0 ? floor : floor + 1
}

/** Rounds to two decimals, matching the server's `Math.Round(value, 2)` on the shares. */
function round2(value: number): number {
    return roundHalfToEven(value * 100) / 100
}

const TYPES: readonly (keyof CardTypeShare)[] = [
    'creature',
    'artifact',
    'enchantment',
    'instant',
    'sorcery',
    'planeswalker',
    'land',
]

function isType(card: DeckCardFacts, type: string): boolean {
    return card.typeLine.toLowerCase().includes(type.toLowerCase())
}

function total(cards: readonly DeckCardFacts[]): number {
    return cards.reduce((sum, card) => sum + card.count, 0)
}

function percent(part: number, whole: number): number {
    return round2((part * 100) / whole)
}

function shareOfColor(cards: readonly DeckCardFacts[], whole: number, color: string): number {
    const part = cards
        .filter((card) => card.colors.some((c) => c.toUpperCase() === color))
        .reduce((sum, card) => sum + card.count, 0)

    return percent(part, whole)
}

function shareOfType(cards: readonly DeckCardFacts[], whole: number, type: string): number {
    const part = cards
        .filter((card) => isType(card, type))
        .reduce((sum, card) => sum + card.count, 0)

    return percent(part, whole)
}

const EMPTY_TYPES: CardTypeShare = {
    creature: 0,
    artifact: 0,
    enchantment: 0,
    instant: 0,
    sorcery: 0,
    planeswalker: 0,
    land: 0,
}

export function describeDeck(cards: readonly DeckCardFacts[]): DeckStatistics {
    const whole = total(cards)

    if (whole === 0) {
        return {
            cardCount: 0,
            colors: { white: 0, blue: 0, black: 0, red: 0, green: 0 },
            cardTypes: { ...EMPTY_TYPES },
            averageCmc: 0,
            curve: [],
        }
    }

    const colors: ColorShare = {
        white: shareOfColor(cards, whole, 'W'),
        blue: shareOfColor(cards, whole, 'U'),
        black: shareOfColor(cards, whole, 'B'),
        red: shareOfColor(cards, whole, 'R'),
        green: shareOfColor(cards, whole, 'G'),
    }

    const cardTypes = Object.fromEntries(
        TYPES.map((type) => [type, shareOfType(cards, whole, type)]),
    ) as unknown as CardTypeShare

    // Lands are excluded: a land has no mana value, and counting zeroes drags the average toward
    // nothing and makes two decks with different spells look alike.
    const spells = cards.filter((card) => !isType(card, 'land'))
    const spellCount = total(spells)
    const averageCmc = spellCount === 0
        ? 0
        : round2(spells.reduce((sum, card) => sum + card.cmc * card.count, 0) / spellCount)

    const buckets = new Map<number, number>()

    for (const card of spells) {
        const bucket = roundHalfToEven(card.cmc)
        buckets.set(bucket, (buckets.get(bucket) ?? 0) + card.count)
    }

    const curve = [...buckets.entries()].map(([cmc, count]) => ({ cmc, count }))

    // `.map` above just built this array, so there is nothing shared to mutate. `toSorted` would be
    // the safer default, but it is ES2023 and this project targets ES2022.
    // oxlint-disable-next-line unicorn/no-array-sort
    curve.sort((a, b) => a.cmc - b.cmc)

    return { cardCount: whole, colors, cardTypes, averageCmc, curve }
}
