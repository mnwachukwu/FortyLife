import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError, searchCards, type Card, type CardPage } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { ManaCost } from '../components/Symbols.tsx'

function Result({ card }: { card: Card }) {
    const art = card.images?.small ?? card.faces[0]?.images?.small ?? null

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
                    {card.name} <ManaCost cost={card.manaCost} />
                </span>
            </Link>
            <span className="result-meta">
                <i className={`ss ss-${card.setCode} ss-${card.rarity}`} aria-hidden="true" />{' '}
                {card.setName}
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
