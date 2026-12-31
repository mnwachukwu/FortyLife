import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError, searchCards, type Card, type CardPage } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { ColorPie } from '../components/ColorPie.tsx'
import { ManaCost } from '../components/Symbols.tsx'

function Result({ card }: { card: Card }) {
    const art = card.images?.small ?? card.faces[0]?.images?.small ?? null

    // The old table had a Color column and a Color Identity column, which are not the same thing:
    // a card's colors come from its cost, its identity from everything on it. A double-faced card
    // keeps its colors on the faces.
    const colors = card.colors.length > 0 ? card.colors : (card.faces[0]?.colors ?? [])
    const typeLine = card.typeLine !== '' ? card.typeLine : (card.faces[0]?.typeLine ?? '')

    // ⚠ A double-faced card's top-level manaCost is EMPTY — Scryfall puts the cost on each face, and
    // only the combined name and type line are promoted. Without this fallback every transforming
    // card in a result list showed no cost at all. The back face is shown too when it has one, which
    // is where the old table put an icon with the cost in its tooltip.
    const faceCosts = card.faces.map((face) => face.manaCost).filter((cost) => cost !== '')
    const costs = card.manaCost !== '' ? [card.manaCost] : faceCosts

    return (
        <li className="result">
            <Link to={`/cards/${card.scryfallId}`} className="result-link">
                {art !== null && (
                    <img
                        className="mtg-card card-shadow"
                        src={art}
                        alt=""
                        width={146}
                        height={204}
                        loading="lazy"
                    />
                )}
                <span className="result-name">
                    {card.name}{' '}
                    {costs.map((cost, index) => (
                        <span key={cost}>
                            {index > 0 && <span className="face-divider"> // </span>}
                            <ManaCost cost={cost} />
                        </span>
                    ))}
                </span>
            </Link>
            {typeLine !== '' && <span className="result-type">{typeLine}</span>}
            <span className="result-meta">
                <i className={`ss ss-${card.setCode} ss-${card.rarity}`} aria-hidden="true" />{' '}
                {card.setName}
                <span className="result-pies">
                    <ColorPie colors={colors} label="Color" />
                    <ColorPie colors={card.colorIdentity} label="Color identity" />
                </span>
            </span>
        </li>
    )
}

export function Cards() {
    const [params, setParams] = useSearchParams()
    const query = params.get('q') ?? ''
    const page = Number(params.get('page') ?? '1')
    const [draft, setDraft] = useState(query)
    const [results, setResults] = useState<CardPage | null>(null)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)

    // One request in flight per query: a keystroke that supersedes an earlier search aborts it
    // rather than racing it, so results cannot arrive out of order.
    const inFlight = useRef<AbortController | null>(null)

    useEffect(() => {
        if (query === '') {
            setResults(null)

            return
        }

        inFlight.current?.abort()
        const controller = new AbortController()
        inFlight.current = controller
        setBusy(true)
        setNotice(null)

        searchCards(query, page, controller.signal).then(
            (found) => {
                setResults(found)
                setBusy(false)
            },
            (error: unknown) => {
                if (controller.signal.aborted) return

                setResults(null)
                setBusy(false)
                setNotice({
                    severity: 'error',
                    message:
                        error instanceof ApiError && error.status === 404
                            ? 'Nothing matched that search.'
                            : 'That search could not be run. Scryfall may be unreachable.',
                })
            },
        )

        return () => controller.abort()
    }, [query, page])

    function submit(event: FormEvent) {
        event.preventDefault()
        setParams(draft === '' ? {} : { q: draft, page: '1' })
    }

    return (
        <>
            <h1>Cards</h1>

            <form className="search" onSubmit={submit} role="search">
                <div className="field">
                    <label htmlFor="q">Search</label>
                    <input
                        id="q"
                        type="search"
                        value={draft}
                        placeholder="lightning bolt, or t:dragon c:r"
                        onChange={(event) => setDraft(event.target.value)}
                    />
                    <span className="hint">
                        Scryfall syntax works here:{' '}
                        <code>t:creature</code>, <code>c:wu</code>, <code>cmc&lt;=3</code>.
                    </span>
                </div>
                <button type="submit" className="button" disabled={busy}>
                    {busy ? 'Searching…' : 'Search'}
                </button>
            </form>

            <Alert notice={notice} />

            {results !== null && (
                <>
                    <p className="count">
                        {results.totalCards.toLocaleString()}{' '}
                        {results.totalCards === 1 ? 'card' : 'cards'}
                    </p>

                    <ul className="results">
                        {results.cards.map((card) => (
                            <Result key={card.scryfallId} card={card} />
                        ))}
                    </ul>

                    <nav className="pager" aria-label="Results">
                        {page > 1 && (
                            <button
                                type="button"
                                className="button secondary"
                                onClick={() => setParams({ q: query, page: String(page - 1) })}
                            >
                                Previous
                            </button>
                        )}
                        <span>Page {page}</span>
                        {results.hasMore && (
                            <button
                                type="button"
                                className="button secondary"
                                onClick={() => setParams({ q: query, page: String(page + 1) })}
                            >
                                Next
                            </button>
                        )}
                    </nav>
                </>
            )}
        </>
    )
}
