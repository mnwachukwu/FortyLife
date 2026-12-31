/*
 * The lookup behind the symbol renderer, kept free of JSX so it can be tested on its own.
 */

// Symbols whose class is not just the braces' contents lowercased.
const NAMED: Readonly<Record<string, string>> = {
    T: 'tap',
    Q: 'untap',
    '1/2': '1-2',
    '∞': 'infinity',
    CHAOS: 'chaos',
    PW: 'planeswalker',
    A: 'artifact',
}

/** The highest loyalty value the font draws. Anything past it has no glyph. */
export const MAX_LOYALTY = 20

/** Splits on the symbol itself, so the captures land in the odd positions. */
export const SYMBOL = /(\{[^}]+\})/g

/*
 * ⚠ Anchored to the start of a line, which is the point.
 *
 * The MVC version matched `+1:` anywhere, so it drew a loyalty badge inside reminder text. A
 * loyalty ability is only ever the first thing on its line, and a line that opens with a mana
 * symbol — `{R}: All creatures...` — is an activated ability, not a loyalty one.
 *
 * Scryfall writes the minus as U+2212, not a hyphen, so both are accepted. A bare `3:` matches
 * nothing: only `+N:`, `-N:` and `0:` are loyalty costs.
 */
export const LOYALTY = /^(?:([+\u2212-])(\d+|X)|(0)):\s*/

/**
 * The Mana class for one symbol's contents, or null when the font has no glyph for it.
 *
 * A hybrid or Phyrexian symbol drops its slash — `{W/U}` is `ms-wu`, `{R/P}` is `ms-rp` — except
 * `{1/2}`, which the font spells `ms-1-2`.
 */
export function classFor(symbol: string): string | null {
    const named = NAMED[symbol.toUpperCase()] ?? NAMED[symbol]

    if (named !== undefined) {
        return `ms-${named}`
    }

    const slug = symbol.toLowerCase().replaceAll('/', '')

    // Only the shapes the font actually carries: a mana letter, a hybrid pair, a generic number, or
    // X/Y/Z. Anything else keeps its braces rather than becoming an empty box.
    return /^(?:[wubrgcspxyz]|[wubrg2][wubrgp]|\d+)$/.test(slug) ? `ms-${slug}` : null
}

export interface Loyalty {
    /** `ms-loyalty-up`, `ms-loyalty-down`, or `ms-loyalty-zero`. */
    direction: string
    /** The value's class suffix: a number, or `x`. */
    value: string
    /** What the badge reads, for a screen reader. */
    label: string
    /** The rest of the line, with the cost removed — the font draws the number itself. */
    rest: string
}

/** The loyalty cost a line opens with, or null when it does not open with one. */
export function readLoyalty(line: string): Loyalty | null {
    const match = LOYALTY.exec(line)

    if (match === null) {
        return null
    }

    // Group 3 is a bare `0:`; groups 1 and 2 are a signed cost.
    const zero = match[3] !== undefined
    const sign = zero ? '' : match[1]
    const amount = zero ? '0' : match[2]
    const value = amount.toUpperCase() === 'X' ? 'x' : amount

    if (value !== 'x' && Number(value) > MAX_LOYALTY) {
        return null
    }

    return {
        // Zero has its own class: the badge is a flat tablet rather than an arrow.
        direction: sign === '+' ? 'ms-loyalty-up' : zero ? 'ms-loyalty-zero' : 'ms-loyalty-down',
        value,
        label: `${sign}${amount} loyalty`,
        rest: line.slice(match[0].length),
    }
}
