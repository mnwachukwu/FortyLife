import { render, screen } from '@testing-library/react'
import { ColorPie } from './ColorPie.tsx'

/**
 * ⚠ The numbers here were measured against `CardParsingEngine.RenderColorWheel`, the C# this was
 * ported from, for all six cases. They are not a description of the port — they are the original's
 * output. A change that makes these fail has diverged from the old site.
 */
function segments(): { offset: string; value: string; bg: string }[] {
    return [...document.querySelectorAll('.pie__segment')].map((node) => {
        const style = (node as HTMLElement).style

        return {
            offset: style.getPropertyValue('--offset'),
            value: style.getPropertyValue('--value'),
            bg: style.getPropertyValue('--bg'),
        }
    })
}

const COLORLESS = '#d2d7dd'

describe('the colour wheel', () => {
    it('draws a colourless card as two grey halves', () => {
        render(<ColorPie colors={[]} label="Color" />)

        expect(segments()).toEqual([
            { offset: '0', value: '50', bg: COLORLESS },
            { offset: '50', value: '50', bg: COLORLESS },
        ])
    })

    // ⚠ A segment covers at most half the circle, so one colour still emits two of them.
    it('draws one colour as two halves of that colour', () => {
        render(<ColorPie colors={['R']} label="Color" />)

        expect(segments()).toEqual([
            { offset: '0', value: '50', bg: '#ff5050' },
            { offset: '50', value: '50', bg: '#ff5050' },
        ])
    })

    it('draws two colours as one half each', () => {
        render(<ColorPie colors={['W', 'U']} label="Color" />)

        expect(segments()).toEqual([
            { offset: '0', value: '50', bg: '#ffff99' },
            { offset: '50', value: '50', bg: '#3366ff' },
        ])
    })

    // ⚠ The last of three takes 34 rather than 33, so the parts reach 100 and leave no seam. That is
    // the original's own fix, not a rounding slip in the port.
    it('gives the last of three segments the extra point', () => {
        render(<ColorPie colors={['W', 'U', 'B']} label="Color" />)

        const drawn = segments()

        expect(drawn.map((one) => [Number(one.offset), Number(one.value)])).toEqual([
            [0, 33],
            [33, 33],
            [66, 34],
        ])
        expect(Number(drawn[2].offset) + Number(drawn[2].value)).toBe(100)
    })

    it.each([
        [['W', 'U', 'B', 'R'], 25],
        [['W', 'U', 'B', 'R', 'G'], 20],
    ])('divides %s colours evenly', (colors, step) => {
        render(<ColorPie colors={colors} label="Color" />)

        const drawn = segments()

        expect(drawn).toHaveLength(colors.length)
        expect(drawn.every((one) => Number(one.value) === step)).toBe(true)
        expect(Number(drawn.at(-1)!.offset) + step).toBe(100)
    })

    // ⚠ Sorted into WUBRG whatever order they arrive in, as the C# did. A pie that drew them in
    // arrival order would be a different picture for the same card.
    it('sorts into WUBRG order regardless of the order given', () => {
        render(<ColorPie colors={['G', 'W', 'B']} label="Color" />)

        expect(segments().map((one) => one.bg)).toEqual(['#ffff99', '#3b373d', '#69e569'])
    })

    it('names the colours for a screen reader, since the wheel is 20 pixels wide', () => {
        render(<ColorPie colors={['W', 'U']} label="Color identity" />)

        expect(screen.getByRole('img')).toHaveAccessibleName('Color identity: White and Blue')
    })

    it('says colourless rather than nothing for a card with no colours', () => {
        render(<ColorPie colors={[]} label="Color" />)

        expect(screen.getByRole('img')).toHaveAccessibleName('Color: Colorless')
    })
})
