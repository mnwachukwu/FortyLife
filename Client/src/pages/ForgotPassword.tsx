import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { forgotPassword } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'

export function ForgotPassword() {
    const [email, setEmail] = useState('')
    const [sent, setSent] = useState(false)
    const [notice, setNotice] = useState<Notice | null>(null)
    const [busy, setBusy] = useState(false)

    async function submit(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)

        try {
            await forgotPassword(email)
            setSent(true)
        } catch {
            setNotice({ severity: 'error', message: 'Could not reach the server. Try again shortly.' })
        } finally {
            setBusy(false)
        }
    }

    if (sent) {
        return (
            <>
                <h1>Check your email</h1>
                {/* Says nothing about whether the address has an account: the server answers the same
                    way either way, and a page that reported the difference would undo that. */}
                <p>
                    If <strong>{email}</strong> has a confirmed account, a reset link is on its way. It
                    is good for two hours and can be used once.
                </p>
                <p>
                    <Link to="/sign-in">Back to signing in</Link>
                </p>
            </>
        )
    }

    return (
        <>
            <h1>Forgot your password</h1>
            <p>Give the address on the account and we will send a link to choose a new password.</p>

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

                <div className="form-actions">
                    <button type="submit" className="button" disabled={busy}>
                        {busy ? 'Sending…' : 'Send the link'}
                    </button>
                    <Link to="/sign-in">Remembered it?</Link>
                </div>
            </form>
        </>
    )
}
