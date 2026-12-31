import { formatColors } from './cardNotes.ts'

/**
 * The colour wheel from the old search results table, ported from
 * `FortyLife.Core.CardParsingEngine.RenderColorWheel` and `legacy/ColorPie.css`.
 *
 * ⚠ Mirrors `CardParsingEngine.WubrgHtmlColors` value for value. These are the old site's own
 * swatches, not the mana-symbol palette.
 */
const PIE_COLORS: Record<string, string> = {
    W: '#ffff99',
    U: '#3366ff',
    B: '#3b373d',
    R: '#ff5050',
    G: '#69e569',
}

const COLORLESS = '#d2d7dd'

/** Mirrors `CardParsingEngine.WubrgOrder`. */
const WUBRG = 'WUBRG'

interface Segment {
    offset: number
    value: number
    background: string
}

/**
 * ⚠ A segment can cover at most half the circle, which is why one colour emits two of them and a
 * colourless card emits two halves rather than one whole. The three-colour case ends on 34 rather
 * than 33 so the parts reach 100 and no one-pixel seam is left — the original's own fix.
 */
function segmentsFor(colors: readonly string[]): Segment[] {
    if (colors.length === 0) {
        return [
            { offset: 0, value: 50, background: COLORLESS },
            { offset: 50, value: 50, background: COLORLESS },
        ]
    }

    // The spread above just built this array, so there is nothing shared to mutate. `toSorted` would
    // be the safer default, but it is ES2023 and this project targets ES2022.
    // oxlint-disable-next-line unicorn/no-array-sort
    const sorted = [...colors].sort((a, b) => WUBRG.indexOf(a) - WUBRG.indexOf(b))

    const step = sorted.length === 3 ? 33 : sorted.length === 4 ? 25 : sorted.length === 5 ? 20 : 50

    const segments: Segment[] = []
    let offset = 0

    for (const color of sorted) {
        const background = PIE_COLORS[color] ?? COLORLESS
        const last = sorted.length === 3 && offset === 66

        segments.push({ offset, value: last ? step + 1 : step, background })
        offset += step

        if (sorted.length === 1) {
            segments.push({ offset, value: step, background })
        }
    }

    return segments
}

/**
 * A card's colors as a wheel. `title` carries the same text the old view put in its tooltip, so the
 * information is available without hovering a 20px circle.
 */
export function ColorPie({ colors, label }: { colors: readonly string[]; label: string }) {
    const described = `${label}: ${formatColors(colors)}`

    return (
        <span className="pie-wrap" title={described}>
            <span className="pie pie-icon-size" role="img" aria-label={described}>
                {segmentsFor(colors).map((segment, index) => (
                    <span
                        // Position in a list rebuilt whenever the card changes, so an index is a
                        // stable identity here. The segments have no identity of their own.
                        key={index}
                        className="pie__segment"
                        style={
                            {
                                '--offset': segment.offset,
                                '--value': segment.value,
                                '--bg': segment.background,
                            } as React.CSSProperties
                        }
                    />
                ))}
            </span>
        </span>
    )
}
