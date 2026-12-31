import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { createDeck, listDecks, type DeckSummary } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { DeckFormat, FORMAT_LABELS } from '../components/deck.ts'
import { useSession } from '../session.tsx'

export function Decks() {
    const { me, loading } = useSession()
    const [decks, setDecks] = useState<DeckSummary[] | null>(null)
    const [name, setName] = useState('')
    const [format, setFormat] = useState<number>(DeckFormat.Commander)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)
    const navigate = useNavigate()

    useEffect(() => {
        if (!me.signedIn) {
            setDecks(null)

            return
        }

        listDecks().then(setDecks, () =>
            setNotice({ severity: 'error', message: 'Your decks could not be loaded.' }),
        )
    }, [me.signedIn])

    async function create(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)

        try {
            const created = await createDeck({ name, description: null, format, isPrivate: false })

            void navigate(`/decks/${created.id}`)
        } catch {
            setNotice({ severity: 'error', message: 'That deck could not be created.' })
        } finally {
            setBusy(false)
        }
    }

    if (loading) {
        return <p>Loading…</p>
    }

    if (!me.signedIn) {
        return (
            <>
                <h1>Your decks</h1>
                <p>
                    <Link to="/sign-in">Sign in</Link> to build decks, or{' '}
                    <Link to="/register">register</Link> for an account.
                </p>
            </>
        )
    }

    return (
        <>
            <h1>Your decks</h1>

            <Alert notice={notice} />

            <form className="search" onSubmit={(event) => void create(event)}>
                <div className="field">
                    <label htmlFor="deck-name">New deck</label>
                    <input
                        id="deck-name"
                        type="text"
                        required
                        maxLength={120}
                        placeholder="Kenrith group hug"
                        value={name}
                        onChange={(event) => setName(event.target.value)}
                    />
                </div>
                <div className="field">
                    <label htmlFor="deck-format">Format</label>
                    <select
                        id="deck-format"
                        value={format}
                        onChange={(event) => setFormat(Number(event.target.value))}
                    >
                        {FORMAT_LABELS.map((label, value) => (
                            <option key={label} value={value}>
                                {label}
                            </option>
                        ))}
                    </select>
                </div>
                <button type="submit" className="button" disabled={busy || name.trim() === ''}>
                    {busy ? 'Creating…' : 'Create'}
                </button>
            </form>

            {decks !== null &&
                (decks.length === 0 ? (
                    <p className="muted">Nothing yet. Create one above.</p>
                ) : (
                    <ul className="collections">
                        {decks.map((deck) => (
                            <li key={deck.id}>
                                <Link to={`/decks/${deck.id}`}>{deck.name}</Link>
                                <span className="result-meta">
                                    {FORMAT_LABELS[deck.format] ?? 'Unknown format'} ·{' '}
                                    {deck.size.toLocaleString()} {deck.size === 1 ? 'card' : 'cards'}
                                    {deck.isPrivate && ' · private'}
                                    {!deck.isPrivate &&
                                        deck.views > 0 &&
                                        ` · ${deck.views.toLocaleString()} views`}
                                </span>
                            </li>
                        ))}
                    </ul>
                ))}
        </>
    )
}
