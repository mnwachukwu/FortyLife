import type { Card } from '../api.ts'

/**
 * The formats the card detail lists, in the site's own order.
 *
 * ⚠ Commander is first, and that is the product's priority rather than an accident: Forty Life is a
 * Commander site. Mirrors the old Views/Search/_Legalities.cshtml, which listed the same thirteen.
 */
export const LEGALITY_FORMATS: readonly { key: string; label: string }[] = [
    { key: 'commander', label: 'Commander' },
    { key: 'duel', label: 'Duel Commander' },
    { key: 'brawl', label: 'Brawl' },
    { key: 'standard', label: 'Standard' },
    // Scryfall renamed this format; the old site labelled it Frontier and so does this.
    { key: 'pioneer', label: 'Frontier' },
    { key: 'modern', label: 'Modern' },
    { key: 'legacy', label: 'Legacy' },
    { key: 'vintage', label: 'Vintage' },
    { key: 'pauper', label: 'Pauper' },
    { key: 'penny', label: 'Penny' },
    { key: 'oldschool', label: 'Old School' },
    { key: 'future', label: 'Future' },
    { key: 'historic', label: 'Historic' },
]

const COLOR_NAMES: Record<string, string> = {
    W: 'White',
    U: 'Blue',
    B: 'Black',
    R: 'Red',
    G: 'Green',
}

export const COMMANDER_RULES_URL = 'https://magic.wizards.com/en/content/commander-format'

export const RESERVED_LIST_URL =
    'https://magic.wizards.com/en/articles/archive/official-reprint-policy-2010-03-10'

/** "White", "White and Blue", "White, Blue, and Black" — the Oxford comma included. */
export function formatColors(colors: readonly string[]): string {
    const names = colors.map((color) => COLOR_NAMES[color] ?? color)

    if (names.length === 0) return 'Colorless'
    if (names.length === 1) return names[0]
    if (names.length === 2) return `${names[0]} and ${names[1]}`

    return `${names.slice(0, -1).join(', ')}, and ${names[names.length - 1]}`
}

/** A double-faced card's colors come from its faces; Scryfall leaves the top-level list empty. */
function colorsOf(card: Card): string[] {
    if (card.colors.length > 0) return card.colors

    return [...new Set(card.faces.flatMap((face) => face.colors))]
}

/** Whether this card may lead a deck, by the same test the server's Commanders.MayCommand uses. */
export function mayCommand(card: Card): boolean {
    const typeLines = [card.typeLine, ...card.faces.map((face) => face.typeLine)]
    const oracle = [card.oracleText, ...card.faces.map((face) => face.oracleText)].join(' ')

    const legendaryCreature = typeLines.some(
        (line) => /legendary/i.test(line) && /creature/i.test(line),
    )

    return (
        (legendaryCreature || /can be your commander/i.test(oracle))
        && card.legalities['commander'] !== 'banned'
    )
}

/** @param text Rendered through OracleText, so mana symbols in a note become glyphs. */
export interface CardNote {
    text: string
    commander: boolean
    reserved: boolean
}

/**
 * The synthesized note the old _NotesAndRulings.cshtml put above the real rulings: mana value,
 * colors, color identity, and the two badges.
 *
 * The old view said "converted mana cost"; Wizards renamed it in 2021. Both appear, current term
 * first, because plenty of players still say CMC.
 */
export function describeCard(card: Card): CardNote {
    // The old view did ToString().Replace(".0", ""); String() already drops a whole number's
    // fraction, so 3 prints as "3" and Ancestral Vision's 0 as "0".
    const mana = String(card.cmc)
    const colors = colorsOf(card)
    const identity = card.colorIdentity

    const colorClause = colors.length === 0
        ? 'it is Colorless'
        : colors.length === 1
            ? `its Color is ${formatColors(colors)}`
            : `its Colors are ${formatColors(colors)}`

    return {
        text:
            `This card's mana value (converted mana cost) is ${mana}, ${colorClause}, `
            + `and its Color Identity is ${formatColors(identity)}.`,
        commander: mayCommand(card),
        reserved: card.reserved,
    }
}
