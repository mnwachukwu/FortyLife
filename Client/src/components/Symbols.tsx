import { Fragment, type ReactNode } from 'react'
import { classFor, readLoyalty, SYMBOL } from './symbols.ts'

/*
 * Mana symbols as elements, not as a string of markup.
 *
 * The MVC site did this with ~55 chained .Replace calls and handed the result to @Html.Raw, so every
 * card's text was interpolated into HTML. Here the text halves stay strings in a ReactNode[] and
 * React escapes them, which is the whole reason this is a component.
 */

/**
 * One line of rules text as nodes.
 *
 * `ms-cost` is what gives a symbol its circle; without it the glyph renders bare.
 */
function renderLine(line: string, keyPrefix: string): ReactNode[] {
    return line.split(SYMBOL).map((part, index) => {
        const key = `${keyPrefix}-${index}`

        if (index % 2 === 0) {
            return <Fragment key={key}>{part}</Fragment>
        }

        const inner = part.slice(1, -1)
        const className = classFor(inner)

        // An unknown symbol stays as the source wrote it. Better a visible `{foo}` than a blank.
        return className === null ? (
            <Fragment key={key}>{part}</Fragment>
        ) : (
            <i key={key} className={`ms ${className} ms-cost`} aria-label={inner} role="img" />
        )
    })
}

/** Rules text with its symbols and loyalty costs drawn, keeping the line breaks. */
export function OracleText({ text }: { text: string }) {
    if (text === '') {
        return null
    }

    return (
        <div className="oracle">
            {text.split('\n').map((line, index) => {
                const loyalty = readLoyalty(line)

                return (
                    <p key={`${index}-${line.slice(0, 12)}`}>
                        {loyalty !== null && (
                            // ⚠ The number is drawn by the font's ::after, so it must not also be
                            // in the text.
                            <i
                                className={`ms ${loyalty.direction} ms-loyalty-${loyalty.value}`}
                                aria-label={loyalty.label}
                                role="img"
                            />
                        )}
                        {renderLine(loyalty?.rest ?? line, String(index))}
                    </p>
                )
            })}
        </div>
    )
}

/** A mana cost on its own, such as the one beside a card's name. */
export function ManaCost({ cost }: { cost: string }) {
    if (cost === '') {
        return null
    }

    return <span className="mana-cost">{renderLine(cost, 'cost')}</span>
}
