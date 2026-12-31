import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { createCollection, listCollections, type CollectionSummary } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { useSession } from '../session.tsx'

export function Collections() {
    const { me, loading } = useSession()
    const [collections, setCollections] = useState<CollectionSummary[] | null>(null)
    const [name, setName] = useState('')
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)
    const navigate = useNavigate()

    useEffect(() => {
        if (!me.signedIn) {
            setCollections(null)

            return
        }

        listCollections().then(setCollections, () =>
            setNotice({ severity: 'error', message: 'Your collections could not be loaded.' }),
        )
    }, [me.signedIn])

    async function create(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)

        try {
            const created = await createCollection({ name, description: null, isPrivate: false })

            void navigate(`/collections/${created.id}`)
        } catch {
            setNotice({ severity: 'error', message: 'That collection could not be created.' })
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
                <h1>Collections</h1>
                <p>
                    <Link to="/sign-in">Sign in</Link> to keep collections, or{' '}
                    <Link to="/register">register</Link> for an account.
                </p>
            </>
        )
    }

    return (
        <>
            <h1>Your collections</h1>

            <Alert notice={notice} />

            <form className="search" onSubmit={(event) => void create(event)}>
                <div className="field">
                    <label htmlFor="name">New collection</label>
                    <input
                        id="name"
                        type="text"
                        required
                        maxLength={120}
                        placeholder="Trade binder"
                        value={name}
                        onChange={(event) => setName(event.target.value)}
                    />
                </div>
                <button type="submit" className="button" disabled={busy || name.trim() === ''}>
                    {busy ? 'Creating…' : 'Create'}
                </button>
            </form>

            {collections !== null &&
                (collections.length === 0 ? (
                    <p className="muted">Nothing yet. Create one above.</p>
                ) : (
                    <ul className="collections">
                        {collections.map((collection) => (
                            <li key={collection.id}>
                                <Link to={`/collections/${collection.id}`}>{collection.name}</Link>
                                <span className="result-meta">
                                    {collection.totalCards.toLocaleString()} cards
                                    {collection.distinctCards !== collection.totalCards &&
                                        ` (${collection.distinctCards.toLocaleString()} distinct)`}
                                    {collection.isPrivate && ' · private'}
                                    {!collection.isPrivate &&
                                        collection.views > 0 &&
                                        ` · ${collection.views.toLocaleString()} views`}
                                </span>
                            </li>
                        ))}
                    </ul>
                ))}
        </>
    )
}
