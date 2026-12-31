import { useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { getAccount, updateAccount, type Account as AccountModel } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { Markdown } from '../components/Markdown.tsx'
import { FORMAT_LABELS } from '../components/deck.ts'
import { useSession } from '../session.tsx'

export function Account() {
    const { me, loading, refresh } = useSession()
    const [account, setAccount] = useState<AccountModel | null>(null)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [editing, setEditing] = useState(false)
    const [displayName, setDisplayName] = useState('')
    const [aboutMe, setAboutMe] = useState('')
    const [saving, setSaving] = useState(false)

    useEffect(() => {
        if (!me.signedIn) {
            setAccount(null)

            return
        }

        const controller = new AbortController()

        getAccount(controller.signal).then(
            (found) => {
                setAccount(found)
                setDisplayName(found.displayName)
                setAboutMe(found.aboutMe ?? '')
            },
            () => {
                if (!controller.signal.aborted) {
                    setNotice({ severity: 'error', message: 'Your account could not be loaded.' })
                }
            },
        )

        return () => controller.abort()
    }, [me.signedIn])

    async function save(event: FormEvent) {
        event.preventDefault()
        setSaving(true)
        setNotice(null)

        try {
            const saved = await updateAccount({
                displayName,
                aboutMe: aboutMe.trim() === '' ? null : aboutMe,
            })

            setAccount(saved)
            setEditing(false)
            setNotice({ severity: 'success', message: 'Saved.' })
            // The header shows the display name, so it has to hear about a change to it.
            await refresh()
        } catch {
            setNotice({ severity: 'error', message: 'That change could not be saved.' })
        } finally {
            setSaving(false)
        }
    }

    if (loading) {
        return <p>Loading…</p>
    }

    if (!me.signedIn) {
        return (
            <>
                <h1>Your account</h1>
                <p>
                    <Link to="/sign-in">Sign in</Link> to see your account, or{' '}
                    <Link to="/register">register</Link> for one.
                </p>
            </>
        )
    }

    if (account === null) {
        return (
            <>
                <Alert notice={notice} />
                {notice === null && <p>Loading…</p>}
            </>
        )
    }

    return (
        <>
            <h1>{account.displayName}</h1>

            <p className="result-meta">
                {account.email}
                {!account.emailConfirmed && ' · address not confirmed'} · joined{' '}
                {new Date(account.createdUtc).toLocaleDateString(undefined, {
                    year: 'numeric',
                    month: 'long',
                    day: 'numeric',
                })}
            </p>

            <Alert notice={notice} />

            {editing ? (
                <form className="form" onSubmit={(event) => void save(event)}>
                    <div className="field">
                        <label htmlFor="display-name">Display name</label>
                        <input
                            id="display-name"
                            type="text"
                            required
                            minLength={2}
                            maxLength={64}
                            value={displayName}
                            onChange={(event) => setDisplayName(event.target.value)}
                        />
                    </div>

                    <div className="field">
                        <label htmlFor="about-me">About you</label>
                        <textarea
                            id="about-me"
                            rows={6}
                            maxLength={4000}
                            value={aboutMe}
                            onChange={(event) => setAboutMe(event.target.value)}
                        />
                        <span className="hint">Markdown. Links, lists, and emphasis.</span>
                    </div>

                    <div className="form-actions">
                        <button type="submit" className="button" disabled={saving}>
                            {saving ? 'Saving…' : 'Save'}
                        </button>
                        <button
                            type="button"
                            className="button secondary"
                            onClick={() => {
                                setDisplayName(account.displayName)
                                setAboutMe(account.aboutMe ?? '')
                                setEditing(false)
                            }}
                        >
                            Cancel
                        </button>
                    </div>
                </form>
            ) : (
                <>
                    {account.aboutMe === null ? (
                        <p className="muted">You have nothing to say about yourself yet.</p>
                    ) : (
                        <Markdown source={account.aboutMe} />
                    )}

                    <p>
                        <button
                            type="button"
                            className="button secondary"
                            onClick={() => setEditing(true)}
                        >
                            Edit profile
                        </button>
                    </p>
                </>
            )}

            {/* The three cards the old Manage view had, minus the four links that were never built. */}
            <div className="account-cards">
                <section className="panel">
                    <h2>
                        Decks <span className="result-meta">{account.deckCount}</span>
                    </h2>

                    {account.recentDecks.length === 0 ? (
                        <p className="muted">No decks yet.</p>
                    ) : (
                        <ul className="collections">
                            {account.recentDecks.map((deck) => (
                                <li key={deck.id}>
                                    <Link to={`/decks/${deck.id}`}>{deck.name}</Link>
                                    <span className="result-meta">
                                        {FORMAT_LABELS[deck.format] ?? 'Unknown format'} ·{' '}
                                        {deck.size.toLocaleString()} cards
                                        {deck.isPrivate && ' · private'}
                                    </span>
                                </li>
                            ))}
                        </ul>
                    )}

                    <p>
                        <Link to="/decks">All decks</Link>
                    </p>
                </section>

                <section className="panel">
                    <h2>
                        Collections <span className="result-meta">{account.collectionCount}</span>
                    </h2>

                    {account.recentCollections.length === 0 ? (
                        <p className="muted">No collections yet.</p>
                    ) : (
                        <ul className="collections">
                            {account.recentCollections.map((collection) => (
                                <li key={collection.id}>
                                    <Link to={`/collections/${collection.id}`}>
                                        {collection.name}
                                    </Link>
                                    <span className="result-meta">
                                        {collection.totalCards.toLocaleString()} cards
                                        {collection.isPrivate && ' · private'}
                                    </span>
                                </li>
                            ))}
                        </ul>
                    )}

                    <p>
                        <Link to="/collections">All collections</Link>
                    </p>
                </section>
            </div>
        </>
    )
}
