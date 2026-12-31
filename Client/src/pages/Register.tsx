import { useHCaptcha } from '@pluperfect/hcaptcha'
import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { ApiError, register } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'

// Public by design; the secret half is the server's. Empty until the site key is set, and the
// server refuses an unverified registration outside development.
const SITE_KEY = import.meta.env.VITE_HCAPTCHA_SITE_KEY ?? ''

export function Register() {
    const [email, setEmail] = useState('')
    const [displayName, setDisplayName] = useState('')
    const [password, setPassword] = useState('')
    const [confirmPassword, setConfirmPassword] = useState('')
    const [notice, setNotice] = useState<Notice | null>(null)
    const [errors, setErrors] = useState<Record<string, string | undefined>>({})
    const [done, setDone] = useState(false)
    const [busy, setBusy] = useState(false)
    const execute = useHCaptcha(SITE_KEY)

    async function submit(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)
        setErrors({})

        try {
            await register({
                email,
                displayName,
                password,
                confirmPassword,
                captchaToken: SITE_KEY === '' ? null : await execute(),
            })

            setDone(true)
        } catch (error) {
            if (error instanceof ApiError && error.status === 400) {
                setErrors({
                    email: error.forField('email'),
                    displayName: error.forField('displayName'),
                    password: error.forField('password'),
                    confirmPassword: error.forField('confirmPassword'),
                    captchaToken: error.forField('captchaToken'),
                })
                setNotice({ severity: 'error', message: 'Check the form and try again.' })
            } else {
                setNotice({ severity: 'error', message: 'Could not reach the server. Try again shortly.' })
            }
        } finally {
            setBusy(false)
        }
    }

    if (done) {
        return (
            <>
                <h1>Check your email</h1>
                <p>
                    A confirmation link is on its way to <strong>{email}</strong>. It is good for seven
                    days. Confirm the address and you can sign in.
                </p>
                <p>
                    <Link to="/sign-in">Back to signing in</Link>
                </p>
            </>
        )
    }

    return (
        <>
            <h1>Register</h1>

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
                    {errors.email && <span className="error">{errors.email}</span>}
                </div>

                <div className="field">
                    <label htmlFor="displayName">Display name</label>
                    <input
                        id="displayName"
                        type="text"
                        autoComplete="nickname"
                        required
                        minLength={2}
                        maxLength={64}
                        value={displayName}
                        onChange={(event) => setDisplayName(event.target.value)}
                    />
                    <span className="hint">Shown on your public collections.</span>
                    {errors.displayName && <span className="error">{errors.displayName}</span>}
                </div>

                <div className="field">
                    <label htmlFor="password">Password</label>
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
                    <label htmlFor="confirmPassword">Confirm password</label>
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

                {errors.captchaToken && <p className="error">{errors.captchaToken}</p>}

                <div className="form-actions">
                    <button type="submit" className="button" disabled={busy}>
                        {busy ? 'Registering…' : 'Register'}
                    </button>
                    <Link to="/sign-in">Already have an account?</Link>
                </div>
            </form>
        </>
    )
}
