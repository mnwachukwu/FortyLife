import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import {
    getCard,
    getCardPrices,
    type Card as CardModel,
    type CardFace,
    type CardPrices,
} from '../api.ts'
import { ManaCost, OracleText } from '../components/Symbols.tsx'

const MONEY = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })

const FORMATS = ['standard', 'pioneer', 'modern', 'legacy', 'vintage', 'commander', 'pauper']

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
        </div>
    )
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
                    <tr key={price.subType}>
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
    const [failed, setFailed] = useState(false)

    useEffect(() => {
        const controller = new AbortController()
        setCard(null)
        setPrices(null)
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
        return <p>Loading…</p>
    }

    const image = card.images?.normal ?? card.faces[0]?.images?.normal ?? null

    return (
        <article className="card-page">
            <div className="card-art">
                {image !== null && (
                    <img src={image} alt={card.name} width={488} height={680} />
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
                    {card.releasedAt !== null && (
                        <>
                            <dt>Released</dt>
                            <dd>{card.releasedAt}</dd>
                        </>
                    )}
                </dl>

                <h3>Legality</h3>
                <ul className="legalities">
                    {FORMATS.filter((format) => format in card.legalities).map((format) => (
                        <li key={format} data-legality={card.legalities[format]}>
                            <span className="format">{format}</span>
                            <span className="status">{card.legalities[format].replaceAll('_', ' ')}</span>
                        </li>
                    ))}
                </ul>

                {prices !== null && <Prices prices={prices} />}
            </div>
        </article>
    )
}
