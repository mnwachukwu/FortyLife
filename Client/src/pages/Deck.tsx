import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
    ApiError,
    deleteDeck,
    getDeck,
    getDeckLegality,
    saveDeckCards,
    searchCards,
    updateDeck,
    type Card,
    type DeckCardInput,
    type DeckLegality,
    type DeckView,
} from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { DeckStats } from '../components/DeckStats.tsx'
import { DeckZoneList } from '../components/DeckZoneList.tsx'
import { Markdown } from '../components/Markdown.tsx'
import {
    DeckZone,
    FORMAT_LABELS,
    ZONE_ORDER,
    describeDeck,
    type DeckCardFacts,
} from '../components/deck.ts'
import { useSession } from '../session.tsx'

type Tab = 'cards' | 'stats' | 'details'

export function Deck() {
    const { id } = useParams()
    const deckId = Number(id)
    const { me } = useSession()
    const navigate = useNavigate()

    const [deck, setDeck] = useState<DeckView | null>(null)
    const [cards, setCards] = useState<DeckCardInput[]>([])
    const [legality, setLegality] = useState<DeckLegality | null>(null)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [saving, setSaving] = useState(false)
    const [dirty, setDirty] = useState(false)
    const [description, setDescription] = useState('')
    const [tab, setTab] = useState<Tab>('cards')

    const [query, setQuery] = useState('')
    const [results, setResults] = useState<Card[] | null>(null)
    const [searching, setSearching] = useState(false)
    const inFlight = useRef<AbortController | null>(null)

    // Which row a drag is carrying. A ref rather than state: it changes during a drag and nothing
    // on the page needs to re-render while it does.
    const dragging = useRef<number | null>(null)

    const readOnly = deck === null || !deck.mine

    useEffect(() => {
        if (!Number.isInteger(deckId)) return

        const controller = new AbortController()

        getDeck(deckId, controller.signal).then(
            (found) => {
                setDeck(found)
                setCards(found.cards.map(({ id: _rowId, ...rest }) => rest))
                setDescription(found.description ?? '')
                setDirty(false)
            },
            (error: unknown) => {
                if (controller.signal.aborted) return

                setNotice({
                    severity: 'error',
                    message:
                        error instanceof ApiError && error.status === 404
                            ? 'That deck does not exist, or it is private.'
                            : 'That deck could not be loaded.',
                })
            },
        )

        return () => controller.abort()
    }, [deckId])

    // Re-checked after every save rather than on every keystroke: it asks Scryfall for each card's
    // current legalities, which is not a thing to do per character typed.
    useEffect(() => {
        if (deck === null) return

        const controller = new AbortController()

        setLegality(null)
        getDeckLegality(deckId, controller.signal).then(setLegality, () => {
            if (!controller.signal.aborted) setLegality(null)
        })

        return () => controller.abort()
    }, [deck, deckId])

    useEffect(() => {
        if (query.trim() === '') {
            setResults(null)

            return
        }

        inFlight.current?.abort()
        const controller = new AbortController()
        inFlight.current = controller
        setSearching(true)

        searchCards(query, 1, controller.signal).then(
            (page) => {
                setResults(page.cards)
                setSearching(false)
            },
            () => {
                if (controller.signal.aborted) return

                setResults([])
                setSearching(false)
            },
        )

        return () => controller.abort()
    }, [query])

    const stats = useMemo(() => {
        // The maybeboard is a scratch list, so it is left out of the statistics as well as the
        // legality check.
        const facts: DeckCardFacts[] = cards
            .filter((card) => card.zone !== DeckZone.Maybeboard)
            .map((card) => ({
                count: card.count,
                colors: card.colors === null ? [] : [...card.colors],
                typeLine: card.typeLine ?? '',
                cmc: card.cmc,
            }))

        return describeDeck(facts)
    }, [cards])

    function add(card: Card, zone: DeckZone) {
        setDirty(true)
        setCards((current) => {
            const existing = current.findIndex(
                (row) => row.name === card.name && row.setCode === card.setCode && row.zone === zone,
            )

            if (existing !== -1) {
                return current.map((row, index) =>
                    index === existing ? { ...row, count: row.count + 1 } : row,
                )
            }

            return [
                ...current,
                {
                    zone,
                    scryfallId: card.scryfallId,
                    name: card.name,
                    setCode: card.setCode,
                    setName: card.setName,
                    foil: false,
                    count: 1,
                    typeLine: card.typeLine,
                    cmc: card.cmc,
                    colors: card.colors.join(''),
                },
            ]
        })
    }

    function setCount(index: number, count: number) {
        if (!Number.isInteger(count) || count < 1) return

        setDirty(true)
        setCards((current) =>
            current.map((row, i) => (i === index ? { ...row, count: Math.min(count, 99) } : row)),
        )
    }

    function move(index: number, zone: DeckZone) {
        setDirty(true)
        setCards((current) => {
            const moving = current[index]

            if (moving === undefined || moving.zone === zone) return current

            // Merged where the target zone already holds that printing, so a move never leaves two
            // rows for one card in one zone.
            const target = current.findIndex(
                (row, i) =>
                    i !== index &&
                    row.zone === zone &&
                    row.name === moving.name &&
                    row.setCode === moving.setCode,
            )

            if (target === -1) {
                return current.map((row, i) => (i === index ? { ...row, zone } : row))
            }

            return current
                .map((row, i) =>
                    i === target ? { ...row, count: row.count + moving.count } : row,
                )
                .filter((_row, i) => i !== index)
        })
    }

    function remove(index: number) {
        setDirty(true)
        setCards((current) => current.filter((_row, i) => i !== index))
    }

    async function save() {
        setSaving(true)
        setNotice(null)

        try {
            const saved = await saveDeckCards(deckId, cards)

            setDeck(saved)
            setCards(saved.cards.map(({ id: _rowId, ...rest }) => rest))
            setDirty(false)
            setNotice({ severity: 'success', message: 'Saved.' })
        } catch {
            setNotice({ severity: 'error', message: 'That deck could not be saved.' })
        } finally {
            setSaving(false)
        }
    }

    async function saveDescription() {
        if (deck === null || description === (deck.description ?? '')) return

        try {
            await updateDeck(deckId, {
                name: deck.name,
                description: description === '' ? null : description,
                format: deck.format,
                isPrivate: deck.isPrivate,
            })
            setDeck({ ...deck, description: description === '' ? null : description })
        } catch {
            setNotice({ severity: 'error', message: 'That description could not be saved.' })
        }
    }

    async function rename(name: string, format: number, isPrivate: boolean) {
        if (deck === null) return

        try {
            await updateDeck(deckId, { name, description: deck.description, format, isPrivate })
            setDeck({ ...deck, name, format, isPrivate })
        } catch {
            setNotice({ severity: 'error', message: 'That change could not be saved.' })
        }
    }

    async function destroy() {
        try {
            await deleteDeck(deckId)
            void navigate('/decks')
        } catch {
            setNotice({ severity: 'error', message: 'That deck could not be deleted.' })
        }
    }

    if (deck === null) {
        return (
            <>
                <Alert notice={notice} />
                {notice === null && <p>Loading…</p>}
            </>
        )
    }

    return (
        <>
            <h1>{deck.name}</h1>

            <p className="result-meta">
                {FORMAT_LABELS[deck.format] ?? 'Unknown format'}
                {deck.ownerDisplayName !== null && !deck.mine && ` · by ${deck.ownerDisplayName}`}
                {deck.isPrivate && ' · private'}
                {!deck.isPrivate && deck.views > 0 && ` · ${deck.views.toLocaleString()} views`}
            </p>

            <Alert notice={notice} />

            {deck.description !== null && deck.description !== '' && (
                <Markdown source={deck.description} />
            )}

            {/* Tabs at narrow widths, three columns on desktop. CSS hides the buttons above the
                breakpoint and shows every panel at once. */}
            <div className="deck-tabs" role="tablist" aria-label="Deck sections">
                {(
                    [
                        ['cards', 'Cards'],
                        ['stats', 'Statistics'],
                        ['details', 'Details'],
                    ] as const
                ).map(([key, label]) => (
                    <button
                        key={key}
                        type="button"
                        role="tab"
                        aria-selected={tab === key}
                        aria-controls={`deck-panel-${key}`}
                        onClick={() => setTab(key)}
                    >
                        {label}
                    </button>
                ))}
            </div>

            <div className="deck-builder" data-tab={tab}>
                <div className="deck-panel deck-panel-search" id="deck-panel-details">
                    {!readOnly && (
                        <>
                            <h3>Add cards</h3>
                            <div className="field">
                                <label htmlFor="deck-search">Search</label>
                                <input
                                    id="deck-search"
                                    type="search"
                                    value={query}
                                    placeholder="Lightning Bolt"
                                    onChange={(event) => setQuery(event.target.value)}
                                />
                            </div>

                            {searching && <p className="muted">Searching…</p>}

                            {results !== null && !searching && (
                                results.length === 0 ? (
                                    <p className="muted">Nothing matched.</p>
                                ) : (
                                    <ul className="deck-results">
                                        {results.slice(0, 20).map((card) => (
                                            <li key={card.scryfallId}>
                                                <Link to={`/cards/${card.scryfallId}`}>
                                                    {card.name}
                                                </Link>
                                                <span className="result-meta">
                                                    {card.setCode?.toUpperCase()}
                                                </span>
                                                <span className="deck-add-buttons">
                                                    {ZONE_ORDER.map((zone) => (
                                                        <button
                                                            key={zone.zone}
                                                            type="button"
                                                            onClick={() => add(card, zone.zone)}
                                                            title={`Add to ${zone.label.toLowerCase()}`}
                                                        >
                                                            {zone.label === 'Main deck'
                                                                ? 'Main'
                                                                : zone.label}
                                                        </button>
                                                    ))}
                                                </span>
                                            </li>
                                        ))}
                                    </ul>
                                )
                            )}
                        </>
                    )}

                    <h3>Details</h3>
                    <p className="result-meta">
                        Created {new Date(deck.createdUtc).toLocaleDateString()} · updated{' '}
                        {new Date(deck.updatedUtc).toLocaleDateString()}
                    </p>

                    {deck.mine && (
                        <div className="field">
                            <label htmlFor="deck-description">Description</label>
                            <textarea
                                id="deck-description"
                                rows={6}
                                maxLength={8000}
                                value={description}
                                onChange={(event) => setDescription(event.target.value)}
                                onBlur={() => void saveDescription()}
                            />
                            <span className="hint">
                                Markdown. Headings, bold, lists, and links to http, https, or mailto.
                                Saved when you click away.
                            </span>
                        </div>
                    )}

                    {deck.mine && (
                        <div className="deck-actions">
                            <label className="deck-toggle">
                                <input
                                    type="checkbox"
                                    checked={deck.isPrivate}
                                    onChange={(event) =>
                                        void rename(deck.name, deck.format, event.target.checked)
                                    }
                                />
                                Private
                            </label>

                            <select
                                value={deck.format}
                                aria-label="Format"
                                onChange={(event) =>
                                    void rename(deck.name, Number(event.target.value), deck.isPrivate)
                                }
                            >
                                {FORMAT_LABELS.map((label, value) => (
                                    <option key={label} value={value}>
                                        {label}
                                    </option>
                                ))}
                            </select>

                            <button type="button" className="button secondary" onClick={() => void destroy()}>
                                Delete deck
                            </button>
                        </div>
                    )}
                </div>

                <div className="deck-panel deck-panel-cards" id="deck-panel-cards">
                    {deck.mine && (
                        <p className="deck-save">
                            <button
                                type="button"
                                className="button"
                                onClick={() => void save()}
                                disabled={saving || !dirty}
                            >
                                {saving ? 'Saving…' : dirty ? 'Save changes' : 'Saved'}
                            </button>
                        </p>
                    )}

                    {ZONE_ORDER.map((zone) => (
                        <DeckZoneList
                            key={zone.zone}
                            zone={zone.zone}
                            label={zone.label}
                            cards={cards.filter((card) => card.zone === zone.zone)}
                            indexOf={(card) => cards.indexOf(card)}
                            onCount={setCount}
                            onMove={move}
                            onRemove={remove}
                            onDragCard={(index) => {
                                dragging.current = index
                            }}
                            onDropCard={(target) => {
                                if (dragging.current !== null) move(dragging.current, target)

                                dragging.current = null
                            }}
                            readOnly={readOnly}
                        />
                    ))}
                </div>

                <div className="deck-panel deck-panel-stats" id="deck-panel-stats">
                    <DeckStats stats={stats} legality={legality} />
                </div>
            </div>

            {!me.signedIn && (
                <p className="muted">
                    <Link to="/sign-in">Sign in</Link> to build your own.
                </p>
            )}
        </>
    )
}
