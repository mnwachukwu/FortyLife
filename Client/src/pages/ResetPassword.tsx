import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { ApiError, resetPassword } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'

export function ResetPassword() {
    const [params] = useSearchParams()
    const code = params.get('code')
    const [password, setPassword] = useState('')
    const [confirmPassword, setConfirmPassword] = useState('')
    const [notice, setNotice] = useState<Notice | null>(null)
    const [errors, setErrors] = useState<Record<string, string | undefined>>({})
    const [done, setDone] = useState(false)
    const [busy, setBusy] = useState(false)

    async function submit(event: FormEvent) {
        event.preventDefault()

        if (code === null) return

        setBusy(true)
        setNotice(null)
        setErrors({})

        try {
            await resetPassword(code, password, confirmPassword)
            setDone(true)
        } catch (error) {
            if (error instanceof ApiError && error.status === 400) {
                setErrors({
                    password: error.forField('password'),
                    confirmPassword: error.forField('confirmPassword'),
                })

                // A refused token and a rejected password are both 400s. Only the token case has no
                // field attached to it.
                const fields = error.forField('password') ?? error.forField('confirmPassword')

                setNotice({
                    severity: 'error',
                    message:
                        fields === undefined
                            ? 'That link is no longer good. Reset links last two hours and work once; ask for a fresh one.'
                            : 'Check the form and try again.',
                })
            } else {
                setNotice({ severity: 'error', message: 'Could not reach the server. Try again shortly.' })
            }
        } finally {
            setBusy(false)
        }
    }

    if (code === null) {
        return (
            <>
                <h1>That link is incomplete</h1>
                <p>
                    Open the link from the email in full, or{' '}
                    <Link to="/forgot-password">ask for a new one</Link>.
                </p>
            </>
        )
    }

    if (done) {
        return (
            <>
                <h1>Password changed</h1>
                <p>
                    Every device is signed out, including this one.{' '}
                    <Link to="/sign-in">Sign in with the new password</Link>.
                </p>
            </>
        )
    }

    return (
        <>
            <h1>Choose a new password</h1>

            <Alert notice={notice} />

            <form className="form" onSubmit={(event) => void submit(event)}>
                <div className="field">
                    <label htmlFor="password">New password</label>
                    <input
                        id="password"
                        type="password"
                        autoComplete="new-password"
                        required
                        minLength={12}
                        value={password}
                        onChange={(event) => setPassword(event.target.value)}
                    />
                    <span className="hint">At least twelve characters. A phrase beats a word.</span>
                    {errors.password && <span className="error">{errors.password}</span>}
                </div>

                <div className="field">
                    <label htmlFor="confirmPassword">Confirm new password</label>
                    <input
                        id="confirmPassword"
                        type="password"
                        autoComplete="new-password"
                        required
                        value={confirmPassword}
                        onChange={(event) => setConfirmPassword(event.target.value)}
                    />
                    {errors.confirmPassword && <span className="error">{errors.confirmPassword}</span>}
                </div>

                <div className="form-actions">
                    <button type="submit" className="button" disabled={busy}>
                        {busy ? 'Changing…' : 'Change my password'}
                    </button>
                    <Link to="/forgot-password">Ask for a new link</Link>
                </div>
            </form>
        </>
    )
}
