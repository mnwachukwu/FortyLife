import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { listSets, searchCards, type Card, type CardSet } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'

/**
 * The sorts the old Spoilers view offered, mapped onto Scryfall's own `order`.
 *
 * ⚠ "set" is collector-number order. Scryfall's default direction already matches what the old site
 * wanted for each of these — rarity runs mythic first — so no direction is sent.
 */
const SORTS: readonly { order: string; label: string }[] = [
    { order: 'set', label: 'Collector number' },
    { order: 'rarity', label: 'Rarity' },
    { order: 'name', label: 'Name' },
    { order: 'cmc', label: 'Mana value (converted mana cost)' },
]

export function Spoilers() {
    const [params, setParams] = useSearchParams()
    const code = params.get('set')
    const order = params.get('order') ?? SORTS[0].order

    const [sets, setSets] = useState<CardSet[] | null>(null)
    const [cards, setCards] = useState<Card[] | null>(null)
    const [total, setTotal] = useState(0)
    const [hasMore, setHasMore] = useState(false)
    const [page, setPage] = useState(1)
    const [busy, setBusy] = useState(false)
    const [notice, setNotice] = useState<Notice | null>(null)

    const inFlight = useRef<AbortController | null>(null)

    useEffect(() => {
        const controller = new AbortController()

        listSets(controller.signal).then(setSets, () => {
            if (!controller.signal.aborted) {
                setNotice({ severity: 'error', message: 'The set list could not be loaded.' })
            }
        })

        return () => controller.abort()
    }, [])

    // No set in the URL means the newest one, which is what somebody following spoilers wants.
    const chosen = useMemo(
        () => sets?.find((set) => set.code === code) ?? sets?.[0] ?? null,
        [sets, code],
    )

    useEffect(() => setPage(1), [chosen?.code, order])

    useEffect(() => {
        if (chosen === null) return

        inFlight.current?.abort()
        const controller = new AbortController()
        inFlight.current = controller
        setBusy(true)
        setNotice(null)

        searchCards(`set:${chosen.code}`, page, controller.signal, order).then(
            (found) => {
                setCards(found.cards)
                setTotal(found.totalCards)
                setHasMore(found.hasMore)
                setBusy(false)
            },
            () => {
                if (controller.signal.aborted) return

                setCards([])
                setBusy(false)
                setNotice({
                    severity: 'error',
                    message: 'That set could not be loaded. Scryfall may be unreachable.',
                })
            },
        )

        return () => controller.abort()
    }, [chosen, order, page])

    function choose(next: Partial<{ set: string; order: string }>) {
        const merged = new URLSearchParams(params)

        for (const [key, value] of Object.entries(next)) {
            merged.set(key, value)
        }

        setParams(merged)
    }

    const released = chosen?.releasedAt === null ? null : new Date(`${chosen?.releasedAt}T00:00:00`)
    const unreleased = released !== null && released > new Date()

    return (
        <>
            <h1>{chosen?.name ?? 'Spoilers'}</h1>

            <Alert notice={notice} />

            <div className="search">
                <div className="field">
                    <label htmlFor="spoiler-set">Set</label>
                    <select
                        id="spoiler-set"
                        value={chosen?.code ?? ''}
                        disabled={sets === null}
                        onChange={(event) => choose({ set: event.target.value })}
                    >
                        {sets?.map((set) => (
                            <option key={set.code} value={set.code}>
                                {set.name}
                            </option>
                        ))}
                    </select>
                </div>

                <div className="field">
                    <label htmlFor="spoiler-order">Order by</label>
                    <select
                        id="spoiler-order"
                        value={order}
                        onChange={(event) => choose({ order: event.target.value })}
                    >
                        {SORTS.map((sort) => (
                            <option key={sort.order} value={sort.order}>
                                {sort.label}
                            </option>
                        ))}
                    </select>
                </div>
            </div>

            {chosen !== null && (
                <p className="spoiler-badges">
                    <span className="badge" data-kind="code" title="Set code">
                        {chosen.code.toUpperCase()}
                    </span>
                    <span className="badge" data-kind="count">
                        {total.toLocaleString()} {total === 1 ? 'card' : 'cards'}
                    </span>
                    {released !== null && (
                        <span className="badge" data-kind="released" title="Release date">
                            {released.toLocaleDateString(undefined, {
                                year: 'numeric',
                                month: 'long',
                                day: 'numeric',
                            })}
                        </span>
                    )}
                </p>
            )}

            {unreleased && (
                <div className="alert" data-severity="warning">
                    <strong>Heads up.</strong> This set is not out yet and may only be available for
                    pre-order.
                </div>
            )}

            {busy && <p className="muted">Loading…</p>}

            {cards !== null && !busy && (
                cards.length === 0 ? (
                    <p className="muted">No cards previewed for this set yet.</p>
                ) : (
                    <ul className="results">
                        {cards.map((card) => {
                            // The same resolution Cards.tsx uses: a double-faced card carries its
                            // art on the first face rather than on the card.
                            const art = card.images?.normal ?? card.faces[0]?.images?.normal ?? null

                            return (
                                <li className="result" key={card.scryfallId}>
                                    <Link to={`/cards/${card.scryfallId}`} className="result-link">
                                        {art !== null && (
                                            <img
                                                className="mtg-card card-shadow"
                                                src={art}
                                                alt=""
                                                loading="lazy"
                                            />
                                        )}
                                        <span className="result-name">{card.name}</span>
                                    </Link>
                                </li>
                            )
                        })}
                    </ul>
                )
            )}

            {(page > 1 || hasMore) && (
                <div className="pager">
                    <button
                        type="button"
                        className="button secondary"
                        disabled={page === 1 || busy}
                        onClick={() => setPage((current) => current - 1)}
                    >
                        Previous
                    </button>
                    <span className="count">Page {page}</span>
                    <button
                        type="button"
                        className="button secondary"
                        disabled={!hasMore || busy}
                        onClick={() => setPage((current) => current + 1)}
                    >
                        Next
                    </button>
                </div>
            )}
        </>
    )
}
