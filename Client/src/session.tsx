import { createContext, use, useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { getMe, onSignedOut, signOut as endSession, type Me } from './api.ts'

const SIGNED_OUT: Me = {
    signedIn: false,
    id: null,
    email: null,
    displayName: null,
    emailConfirmed: false,
}

interface Session {
    me: Me
    /** True until the first answer from `/auth/me`, so a page can avoid flashing a signed-out header. */
    loading: boolean
    /** Re-reads the session, for after a sign-in or a change to the account. */
    refresh: () => Promise<void>
    signOut: () => Promise<void>
}

const SessionContext = createContext<Session | null>(null)

export function SessionProvider({ children }: { children: ReactNode }) {
    const [me, setMe] = useState<Me>(SIGNED_OUT)
    const [loading, setLoading] = useState(true)

    const refresh = useCallback(async () => {
        try {
            setMe(await getMe())
        } catch {
            // An unreachable API is not a signed-in session, and the header has to render either way.
            setMe(SIGNED_OUT)
        } finally {
            setLoading(false)
        }
    }, [])

    useEffect(() => {
        void refresh()
    }, [refresh])

    // The client reports a refresh that was refused. Nothing else can tell the difference between a
    // session that ended and one request that happened to fail.
    useEffect(() => {
        onSignedOut(() => setMe(SIGNED_OUT))

        return () => onSignedOut(() => {})
    }, [])

    const signOut = useCallback(async () => {
        try {
            await endSession()
        } finally {
            // The cookies are gone whatever the API said, so the page must not keep claiming a session.
            setMe(SIGNED_OUT)
        }
    }, [])

    const value = useMemo<Session>(
        () => ({ me, loading, refresh, signOut }),
        [me, loading, refresh, signOut],
    )

    return <SessionContext value={value}>{children}</SessionContext>
}

export function useSession(): Session {
    const session = use(SessionContext)

    if (session === null) {
        throw new Error('useSession needs a SessionProvider above it.')
    }

    return session
}
