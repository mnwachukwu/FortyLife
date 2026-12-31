import { classFor, MAX_LOYALTY, readLoyalty } from './symbols.ts'

describe('classFor', () => {
    it.each([
        ['W', 'ms-w'], ['U', 'ms-u'], ['B', 'ms-b'], ['R', 'ms-r'], ['G', 'ms-g'],
        ['C', 'ms-c'], ['X', 'ms-x'], ['0', 'ms-0'], ['15', 'ms-15'],
    ])('maps %s to %s', (symbol, expected) => {
        expect(classFor(symbol)).toBe(expected)
    })

    // A hybrid or Phyrexian symbol drops its slash.
    it.each([
        ['W/U', 'ms-wu'],
        ['R/P', 'ms-rp'],
        ['2/W', 'ms-2w'],
        ['1/2', 'ms-1-2'],
    ])('maps %s to %s', (symbol, expected) => {
        expect(classFor(symbol)).toBe(expected)
    })

    it.each([['T', 'ms-tap'], ['Q', 'ms-untap'], ['CHAOS', 'ms-chaos'], ['PW', 'ms-planeswalker']])(
        'maps the named symbol %s to %s',
        (symbol, expected) => {
            expect(classFor(symbol)).toBe(expected)
        },
    )

    it('accepts a lowercase mana letter, since oracle text is not consistent', () => {
        expect(classFor('w')).toBe('ms-w')
    })

    // ⚠ Returning null is what keeps the braces visible. A class the font has no glyph for renders
    // as an empty box, which reads as a missing symbol rather than an unknown one.
    it.each(['', 'HALF', 'W/U/B', 'nonsense', '{W}'])('has no class for %s', (symbol) => {
        expect(classFor(symbol)).toBeNull()
    })
})

describe('readLoyalty', () => {
    it('reads a plus cost', () => {
        expect(readLoyalty('+1: Draw a card.')).toEqual({
            direction: 'ms-loyalty-up',
            value: '1',
            label: '+1 loyalty',
            rest: 'Draw a card.',
        })
    })

    it('reads a minus written with a hyphen', () => {
        expect(readLoyalty('-3: Destroy target creature.')?.direction).toBe('ms-loyalty-down')
    })

    // Scryfall writes the minus as U+2212 rather than a hyphen.
    it('reads a minus written with an actual minus sign', () => {
        const read = readLoyalty('\u22123: Destroy target creature.')

        expect(read?.direction).toBe('ms-loyalty-down')
        expect(read?.value).toBe('3')
    })

    it('gives zero its own flat badge', () => {
        expect(readLoyalty('0: Untap target permanent.')?.direction).toBe('ms-loyalty-zero')
    })

    it('reads an X cost in lowercase, which is how the font spells it', () => {
        expect(readLoyalty('-X: Exile target permanent.')?.value).toBe('x')
    })

    /*
     * ⚠ The MVC version matched `+1:` anywhere in the text, so it drew a loyalty badge inside
     * reminder text. A loyalty ability only ever opens its line.
     */
    it.each([
        ['an activated ability opening with mana', '{R}: All creatures gain haste.'],
        ['a bare number', '3: Do something.'],
        ['a cost that is not at the start', 'Whenever this attacks, +1: draw.'],
        ['ordinary text', 'Flying, vigilance'],
        ['nothing', ''],
    ])('reads no loyalty cost from %s', (_name, line) => {
        expect(readLoyalty(line)).toBeNull()
    })

    it('refuses a value past what the font draws, rather than rendering an empty box', () => {
        expect(readLoyalty(`+${MAX_LOYALTY}: Fine.`)?.value).toBe(String(MAX_LOYALTY))
        expect(readLoyalty(`+${MAX_LOYALTY + 1}: Too far.`)).toBeNull()
    })
})
