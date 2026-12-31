import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
    getCard,
    getCardPrices,
    getCardPrintings,
    getCardRulings,
    type Card as CardModel,
    type CardFace,
    type CardPrices,
    type CardPrinting,
    type CardRuling,
} from '../api.ts'
import {
    COMMANDER_RULES_URL,
    LEGALITY_FORMATS,
    RESERVED_LIST_URL,
    describeCard,
} from '../components/cardNotes.ts'
import { ColorPie } from '../components/ColorPie.tsx'
import { Lotus } from '../components/Lotus.tsx'
import { ManaCost, OracleText } from '../components/Symbols.tsx'

const MONEY = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

const DATE = new Intl.DateTimeFormat('en-US', { month: 'long', day: 'numeric', year: 'numeric' })

function publishedOn(iso: string | null): string {
    if (iso === null) return ''

    const parsed = new Date(`${iso}T00:00:00Z`)

    return Number.isNaN(parsed.valueOf()) ? '' : DATE.format(parsed)
}

function money(value: number | null): string {
    return value === null ? '—' : MONEY.format(value)
}

/** One printable side: a single-faced card, or one half of a double-faced one. */
function Face({ face }: { face: CardFace | CardModel }) {
    return (
        <div className="face">
            <h2>
                {face.name} <ManaCost cost={face.manaCost} />
            </h2>
            <p className="type-line">{face.typeLine}</p>
            <OracleText text={face.oracleText} />

            {face.flavorText !== '' && <p className="flavor">{face.flavorText}</p>}

            {(face.power !== null || face.toughness !== null) && (
                <p className="card-facts">
                    <span>
                        {face.power} <i className="ms ms-power" title="Power" aria-hidden="true" /> /{' '}
                        {face.toughness}{' '}
                        <i className="ms ms-toughness" title="Toughness" aria-hidden="true" />
                    </span>
                </p>
            )}

            {face.loyalty !== null && (
                <p className="card-facts">
                    <span>
                        <i
                            className={`ms ms-loyalty-start ms-loyalty-${face.loyalty}`}
                            aria-hidden="true"
                        />{' '}
                        enters with {face.loyalty} loyalty
                        {face.loyalty === '1' ? ' counter' : ' counters'}
                    </span>
                </p>
            )}
        </div>
    )
}

/**
 * Both faces of a double-faced card, stacked so the container rotates between them.
 *
 * ⚠ Not an image swap: both are rendered and `backface-visibility` hides the one facing away, which
 * is what makes the turn read as a card turning over. From the old Content/CardFlip.css.
 */
function Flip({ card, front, back }: { card: CardModel; front: string; back: string }) {
    const [flipped, setFlipped] = useState(false)

    return (
        <>
            <div className="flip-card" data-flipped={flipped ? '' : undefined}>
                <div className="flip-card-inner">
                    <img
                        className="flip-card-front mtg-card card-shadow"
                        src={front}
                        alt={card.faces[0]?.name ?? card.name}
                        width={488}
                        height={680}
                    />
                    <img
                        className="flip-card-back mtg-card card-shadow"
                        src={back}
                        alt={card.faces[1]?.name ?? card.name}
                        width={488}
                        height={680}
                    />
                </div>
            </div>
            <button type="button" className="button secondary" onClick={() => setFlipped(!flipped)}>
                {flipped
                    ? `Show ${card.faces[0]?.name ?? 'the front'}`
                    : `Show ${card.faces[1]?.name ?? 'the back'}`}
            </button>
        </>
    )
}

/**
 * The printings dropdown, as the old _PrintingsButton.cshtml had it: the current printing on the
 * button, the others in the menu.
 *
 * ⚠ A <details> rather than a listbox, because each entry is a link to another page. A real menu
 * would owe arrow-key navigation and a focus trap; a disclosure owes neither, and the browser
 * already closes it on Escape.
 */
function Printings({ card, printings }: { card: CardModel; printings: CardPrinting[] }) {
    const others = printings.filter((printing) => !printing.isCurrent)

    return (
        <details className="printings">
            <summary>
                <i className={`ss ss-${card.setCode} ss-${card.rarity}`} aria-hidden="true" />{' '}
                {card.setName} [{card.setCode.toUpperCase()}]
            </summary>

            {others.length === 0 ? (
                <p className="muted">No other printings.</p>
            ) : (
                <ul>
                    {others.map((printing) => (
                        <li key={printing.scryfallId}>
                            <Link to={`/cards/${printing.scryfallId}`}>
                                <i
                                    className={`ss ss-${printing.setCode} ss-${printing.rarity}`}
                                    aria-hidden="true"
                                />{' '}
                                {printing.setName} [{printing.setCode.toUpperCase()}]
                            </Link>
                        </li>
                    ))}
                </ul>
            )}
        </details>
    )
}

function Notes({ card, rulings }: { card: CardModel; rulings: CardRuling[] }) {
    const note = describeCard(card)

    return (
        <section>
            <h3>Notes &amp; rulings</h3>
            <div className="rulings">
                <p className="ruling">
                    <span className="note-pies">
                        <ColorPie
                            colors={card.colors.length > 0 ? card.colors : (card.faces[0]?.colors ?? [])}
                            label="Color"
                        />
                        <ColorPie colors={card.colorIdentity} label="Color identity" />
                    </span>
                    {note.text}
                    {note.commander && (
                        <>
                            {' '}
                            This card can be your{' '}
                            <a href={COMMANDER_RULES_URL} target="_blank" rel="noreferrer noopener">
                                Commander
                            </a>
                            . 🛡
                        </>
                    )}
                    {note.reserved && (
                        <>
                            {' '}
                            This card is on the{' '}
                            <a href={RESERVED_LIST_URL} target="_blank" rel="noreferrer noopener">
                                Reserved List
                            </a>
                            . 💔
                        </>
                    )}
                    {card.releasedAt !== null && (
                        <span className="ruling-date">{publishedOn(card.releasedAt)}</span>
                    )}
                </p>

                {rulings.map((ruling) => (
                    <p className="ruling" key={`${ruling.publishedAt ?? ''}-${ruling.comment}`}>
                        <OracleText text={ruling.comment} />
                        <span className="ruling-date">{publishedOn(ruling.publishedAt)}</span>
                    </p>
                ))}
            </div>
        </section>
    )
}

/**
 * TCGplayer's own sub-type names. ⚠ Matched loosely because the list is theirs and grows: "Foil",
 * "Holofoil", "Reverse Holofoil", and "Foil Etched" have all appeared.
 */
function isFoil(subType: string): boolean {
    return subType.toLowerCase().includes('foil')
}

function Prices({ prices }: { prices: CardPrices }) {
    if (prices.tcgPlayerId === null) {
        return <p className="muted">TCGplayer does not carry this printing.</p>
    }

    if (prices.prices.length === 0) {
        return <p className="muted">No prices are listed for this printing right now.</p>
    }

    return (
        <table className="prices">
            <caption>Prices from TCGplayer</caption>
            <thead>
                <tr>
                    <th scope="col">Finish</th>
                    <th scope="col">Market</th>
                    <th scope="col">Low</th>
                    <th scope="col">Mid</th>
                    <th scope="col">High</th>
                </tr>
            </thead>
            <tbody>
                {prices.prices.map((price) => (
                    // The old _TCGPlayerPricing.cshtml ran foil prices through the rainbow cycle,
                    // with a legend reading "Foil prices are highlighted in rainbow." ⚠ The class
                    // goes on the row, not each cell: the animation is inherited.
                    <tr
                        key={price.subType}
                        className={isFoil(price.subType) ? 'color-text-flow' : undefined}
                    >
                        <th scope="row">{price.subType}</th>
                        <td>{money(price.market)}</td>
                        <td>{money(price.low)}</td>
                        <td>{money(price.mid)}</td>
                        <td>{money(price.high)}</td>
                    </tr>
                ))}
            </tbody>
        </table>
    )
}

export function Card() {
    const { id = '' } = useParams()
    const [card, setCard] = useState<CardModel | null>(null)
    const [prices, setPrices] = useState<CardPrices | null>(null)
    const [rulings, setRulings] = useState<CardRuling[]>([])
    const [printings, setPrintings] = useState<CardPrinting[]>([])
    const [failed, setFailed] = useState(false)

    useEffect(() => {
        const controller = new AbortController()
        setCard(null)
        setPrices(null)
        setRulings([])
        setPrintings([])
        setFailed(false)

        getCard(id, controller.signal).then(
            (found) => setCard(found),
            () => {
                if (!controller.signal.aborted) setFailed(true)
            },
        )

        return () => controller.abort()
    }, [id])

    // Asked for separately, and allowed to fail on its own: no keys, or a TCGplayer outage, must
    // not take the card's own page down with it.
    useEffect(() => {
        const controller = new AbortController()

        getCardPrices(id, controller.signal).then(
            (found) => setPrices(found),
            () => undefined,
        )

        return () => controller.abort()
    }, [id])

    // Rulings and printings are each their own request for the same reason as prices: the old site
    // fetched both inline while rendering, so either one being slow held up the whole card.
    useEffect(() => {
        const controller = new AbortController()

        getCardRulings(id, controller.signal).then(
            (found) => setRulings(found),
            () => undefined,
        )

        getCardPrintings(id, controller.signal).then(
            (found) => setPrintings(found),
            () => undefined,
        )

        return () => controller.abort()
    }, [id])

    if (failed) {
        return (
            <>
                <h1>That card is not here</h1>
                <p>
                    <Link to="/cards">Search for it instead</Link>.
                </p>
            </>
        )
    }

    if (card === null) {
        return <Lotus label="Loading this card" />
    }

    const image = card.images?.normal ?? card.faces[0]?.images?.normal ?? null
    const backImage = card.faces[1]?.images?.normal ?? null

    return (
        <article className="card-page">
            <div className="card-art">
                {image !== null && backImage !== null ? (
                    <Flip card={card} front={image} back={backImage} />
                ) : (
                    image !== null && (
                        <img
                            className="mtg-card card-shadow"
                            src={image}
                            alt={card.name}
                            width={488}
                            height={680}
                        />
                    )
                )}
                {card.purchaseUri !== null && (
                    <a
                        className="button"
                        href={card.purchaseUri}
                        target="_blank"
                        rel="noreferrer noopener"
                    >
                        Buy on TCGplayer
                    </a>
                )}
            </div>

            <div className="card-detail">
                {card.isDoubleFaced ? (
                    card.faces.map((face) => <Face key={face.name} face={face} />)
                ) : (
                    <Face face={card} />
                )}

                <dl className="printing">
                    <dt>Set</dt>
                    <dd>
                        <i className={`ss ss-${card.setCode} ss-${card.rarity}`} aria-hidden="true" />{' '}
                        {card.setName} ({card.setCode.toUpperCase()}) #{card.collectorNumber}
                    </dd>
                    <dt>Rarity</dt>
                    <dd className="rarity">{card.rarity}</dd>
                    {card.artist !== null && (
                        <>
                            <dt>Artist</dt>
                            <dd>
                                <i className="ms ms-artist-nib" aria-hidden="true" /> {card.artist}
                            </dd>
                        </>
                    )}
                    {card.releasedAt !== null && (
                        <>
                            <dt>Released</dt>
                            <dd>{publishedOn(card.releasedAt)}</dd>
                        </>
                    )}
                </dl>

                <h3>Legality</h3>
                <ul className="legalities">
                    {LEGALITY_FORMATS.filter(({ key }) => key in card.legalities).map(
                        ({ key, label }) => (
                            <li
                                className="legality"
                                key={key}
                                data-status={card.legalities[key]}
                                title={card.legalities[key].replaceAll('_', ' ')}
                            >
                                {label}
                            </li>
                        ),
                    )}
                </ul>

                <Printings card={card} printings={printings} />

                {prices !== null && <Prices prices={prices} />}
            </div>

            <Notes card={card} rulings={rulings} />
        </article>
    )
}
