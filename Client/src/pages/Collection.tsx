import { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
    deleteCollection,
    getCollection,
    importCardList,
    saveCollectionCards,
    updateCollection,
    type CollectionCardInput,
    type CollectionView,
    type ImportResult,
} from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { Markdown } from '../components/Markdown.tsx'

/** The card list as the format users already know: `0x Name (SET) *F* *CMDR*`. */
function toRawList(collection: CollectionView): string {
    return collection.cards
        .map((card) => {
            const parts = [`${card.count}x ${card.name}`]

            if (card.setCode !== null) parts.push(`(${card.setCode})`)
            if (card.foil) parts.push('*F*')
            if (card.isCommander) parts.push('*CMDR*')

            return parts.join(' ')
        })
        .join('\n')
}

export function Collection() {
    const { id = '' } = useParams()
    const numericId = Number(id)
    const [collection, setCollection] = useState<CollectionView | null>(null)
    const [missing, setMissing] = useState(false)
    const [editing, setEditing] = useState(false)
    const [name, setName] = useState('')
    const [description, setDescription] = useState('')
    const [isPrivate, setIsPrivate] = useState(false)
    const [rawList, setRawList] = useState('')
    const [imported, setImported] = useState<ImportResult | null>(null)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)
    const navigate = useNavigate()

    const load = useCallback(
        (signal?: AbortSignal) =>
            getCollection(numericId, signal).then(
                (found) => {
                    setCollection(found)
                    setName(found.name)
                    setDescription(found.description ?? '')
                    setIsPrivate(found.isPrivate)
                    setRawList(toRawList(found))
                },
                () => {
                    if (signal?.aborted !== true) setMissing(true)
                },
            ),
        [numericId],
    )

    useEffect(() => {
        const controller = new AbortController()
        void load(controller.signal)

        return () => controller.abort()
    }, [load])

    async function saveDetails() {
        setBusy(true)
        setNotice(null)

        try {
            await updateCollection(numericId, {
                name,
                description: description === '' ? null : description,
                isPrivate,
            })

            await load()
            setEditing(false)
            setNotice({ severity: 'success', message: 'Saved.' })
        } catch {
            setNotice({ severity: 'error', message: 'That could not be saved.' })
        } finally {
            setBusy(false)
        }
    }

    async function resolve() {
        setBusy(true)
        setNotice(null)

        try {
            setImported(await importCardList(rawList))
        } catch {
            setNotice({ severity: 'error', message: 'That list could not be checked against Scryfall.' })
        } finally {
            setBusy(false)
        }
    }

    async function saveCards() {
        if (imported === null) return

        setBusy(true)
        setNotice(null)

        // Resolved printings keep their Scryfall id; a name Scryfall did not know is still saved, so
        // a typo or a very new card is not silently dropped from somebody's list.
        const cards: CollectionCardInput[] = [
            ...imported.resolved.map((card) => ({
                scryfallId: card.scryfallId,
                name: card.name,
                setCode: card.setCode,
                setName: card.setName,
                foil: card.foil,
                isCommander: card.isCommander,
                count: card.count,
            })),
            ...imported.unresolved.map((entry) => ({
                scryfallId: null,
                name: entry.name,
                setCode: entry.setCode,
                setName: null,
                foil: entry.foil,
                isCommander: entry.isCommander,
                count: entry.count,
            })),
        ]

        try {
            const saved = await saveCollectionCards(numericId, cards)

            setCollection(saved)
            setRawList(toRawList(saved))
            setImported(null)
            setNotice({ severity: 'success', message: `Saved ${cards.length} rows.` })
        } catch {
            setNotice({ severity: 'error', message: 'That list could not be saved.' })
        } finally {
            setBusy(false)
        }
    }

    async function remove() {
        setBusy(true)

        try {
            await deleteCollection(numericId)
            void navigate('/collections')
        } catch {
            setNotice({ severity: 'error', message: 'That collection could not be deleted.' })
            setBusy(false)
        }
    }

    if (missing) {
        return (
            <>
                <h1>That collection is not here</h1>
                {/* A private collection answers 404 to anyone but its owner, so this is also what a
                    stranger sees for one that does exist. */}
                <p>
                    It may be private, or it may never have existed.{' '}
                    <Link to="/collections">Your own collections</Link>.
                </p>
            </>
        )
    }

    if (collection === null) {
        return <p>Loading…</p>
    }

    return (
        <>
            <h1>{collection.name}</h1>
            <p className="result-meta">
                {collection.ownerDisplayName !== null && `by ${collection.ownerDisplayName} · `}
                {collection.cards.reduce((total, card) => total + card.count, 0).toLocaleString()} cards
                {collection.isPrivate && ' · private'}
                {!collection.isPrivate && ` · ${collection.views.toLocaleString()} views`}
            </p>

            <Alert notice={notice} />

            {/* ⚠ Markdown source rendered to elements. Never dangerouslySetInnerHTML: this text was
                typed by whoever owns the collection, not by us. */}
            {collection.description !== null && !editing && <Markdown source={collection.description} />}

            {collection.mine && !editing && (
                <div className="form-actions">
                    <button type="button" className="button secondary" onClick={() => setEditing(true)}>
                        Edit details
                    </button>
                </div>
            )}

            {collection.mine && editing && (
                <div className="panel">
                    <div className="field">
                        <label htmlFor="name">Name</label>
                        <input
                            id="name"
                            type="text"
                            required
                            maxLength={120}
                            value={name}
                            onChange={(event) => setName(event.target.value)}
                        />
                    </div>

                    <div className="field">
                        <label htmlFor="description">Description</label>
                        <textarea
                            id="description"
                            rows={6}
                            maxLength={10_000}
                            value={description}
                            onChange={(event) => setDescription(event.target.value)}
                        />
                        <span className="hint">
                            Markdown. Headings, bold, lists, and links to http, https, or mailto.
                        </span>
                    </div>

                    <div className="field">
                        <label htmlFor="private">
                            <input
                                id="private"
                                type="checkbox"
                                checked={isPrivate}
                                onChange={(event) => setIsPrivate(event.target.checked)}
                            />{' '}
                            Private
                        </label>
                        <span className="hint">
                            A private collection answers as though it does not exist to anyone else.
                        </span>
                    </div>

                    <div className="form-actions">
                        <button type="button" className="button" disabled={busy} onClick={() => void saveDetails()}>
                            {busy ? 'Saving…' : 'Save'}
                        </button>
                        <button type="button" className="button secondary" onClick={() => setEditing(false)}>
                            Cancel
                        </button>
                    </div>

                    {description !== '' && (
                        <>
                            <h3>Preview</h3>
                            <Markdown source={description} />
                        </>
                    )}
                </div>
            )}

            <h2>Cards</h2>

            {collection.mine ? (
                <>
                    <div className="field">
                        <label htmlFor="list">Card list</label>
                        <textarea
                            id="list"
                            className="card-list"
                            rows={14}
                            value={rawList}
                            onChange={(event) => setRawList(event.target.value)}
                        />
                        <span className="hint">
                            One card a line: <code>4x Lightning Bolt (LEA) *F* *CMDR*</code>. The count,
                            set, foil, and commander markers are all optional.
                        </span>
                    </div>

                    <div className="form-actions">
                        <button type="button" className="button secondary" disabled={busy} onClick={() => void resolve()}>
                            {busy ? 'Checking…' : 'Check against Scryfall'}
                        </button>
                        {imported !== null && (
                            <button type="button" className="button" disabled={busy} onClick={() => void saveCards()}>
                                Save {imported.resolved.length + imported.unresolved.length} rows
                            </button>
                        )}
                    </div>

                    {imported !== null && (
                        <div className="panel import-summary">
                            <p>
                                {imported.resolved.length.toLocaleString()} matched
                                {imported.unresolved.length > 0 &&
                                    `, ${imported.unresolved.length.toLocaleString()} not found`}
                                {imported.errors.length > 0 &&
                                    `, ${imported.errors.length.toLocaleString()} unreadable`}
                                .
                            </p>

                            {imported.unresolved.length > 0 && (
                                <>
                                    <h4>Scryfall knows no such card</h4>
                                    <ul>
                                        {imported.unresolved.map((entry) => (
                                            <li key={`${entry.name}-${entry.setCode ?? ''}`}>
                                                {entry.name}
                                                {entry.setCode !== null && ` (${entry.setCode})`} — saved
                                                anyway, without a printing
                                            </li>
                                        ))}
                                    </ul>
                                </>
                            )}

                            {imported.errors.length > 0 && (
                                <>
                                    <h4>Lines that could not be read</h4>
                                    <ul>
                                        {imported.errors.map((error) => (
                                            <li key={error.line}>
                                                Line {error.line}: {error.message} <code>{error.text}</code>
                                            </li>
                                        ))}
                                    </ul>
                                </>
                            )}
                        </div>
                    )}

                    <div className="form-actions">
                        <button type="button" className="button secondary" disabled={busy} onClick={() => void remove()}>
                            Delete this collection
                        </button>
                    </div>
                </>
            ) : (
                <ul className="collection-cards">
                    {collection.cards.map((card) => (
                        <li key={card.id}>
                            {card.count}× {card.name}
                            {card.setName !== null && <span className="result-meta"> {card.setName}</span>}
                            {card.foil && (
                                // The old _CollectionCardList.cshtml marked a foil with keyrune's
                                // holofoil symbol running the rainbow cycle. The text stays in the
                                // accessible name, since the symbol is a font glyph.
                                <>
                                    {' '}
                                    <i
                                        className="ss ss-htr color-text-flow"
                                        role="img"
                                        aria-label="Foil"
                                        title="Foil"
                                    />
                                </>
                            )}
                        </li>
                    ))}
                </ul>
            )}
        </>
    )
}
