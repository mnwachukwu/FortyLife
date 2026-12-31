import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { signIn, type SignInRefusal } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'
import { useSession } from '../session.tsx'

// Only `lockedOut` and `notConfirmed` name a real state, and reaching either took the right
// password, so neither tells a guesser anything about an address they do not already hold.
const REFUSALS: Record<SignInRefusal, string> = {
    invalid: 'That email address and password do not match an account.',
    lockedOut:
        'Too many failed attempts. This account is locked for fifteen minutes; resetting the password unlocks it now.',
    notConfirmed: 'Confirm your email address before signing in. Check your inbox for the link.',
}

export function SignIn() {
    const [email, setEmail] = useState('')
    const [password, setPassword] = useState('')
    const [rememberMe, setRememberMe] = useState(false)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)
    const { refresh } = useSession()
    const navigate = useNavigate()

    async function submit(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)

        try {
            const result = await signIn(email, password, rememberMe)

            if (!result.ok) {
                setNotice({ severity: 'error', message: REFUSALS[result.reason] })

                return
            }

            await refresh()
            void navigate('/')
        } catch {
            setNotice({ severity: 'error', message: 'Could not reach the server. Try again shortly.' })
        } finally {
            setBusy(false)
        }
    }

    return (
        <>
            <h1>Sign in</h1>

            <Alert notice={notice} />

            <form className="form" onSubmit={(event) => void submit(event)}>
                <div className="field">
                    <label htmlFor="email">Email address</label>
                    <input
                        id="email"
                        type="email"
                        autoComplete="username"
                        required
                        value={email}
                        onChange={(event) => setEmail(event.target.value)}
                    />
                </div>

                <div className="field">
                    <label htmlFor="password">Password</label>
                    <input
                        id="password"
                        type="password"
                        autoComplete="current-password"
                        required
                        value={password}
                        onChange={(event) => setPassword(event.target.value)}
                    />
                </div>

                <div className="field">
                    <label htmlFor="remember">
                        <input
                            id="remember"
                            type="checkbox"
                            checked={rememberMe}
                            onChange={(event) => setRememberMe(event.target.checked)}
                        />{' '}
                        Keep me signed in
                    </label>
                </div>

                <div className="form-actions">
                    <button type="submit" className="button" disabled={busy}>
                        {busy ? 'Signing in…' : 'Sign in'}
                    </button>
                    <Link to="/forgot-password">Forgot your password?</Link>
                </div>
            </form>

            <p>
                No account yet? <Link to="/register">Register</Link>.
            </p>
        </>
    )
}
