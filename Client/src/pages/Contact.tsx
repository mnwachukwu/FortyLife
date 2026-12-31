import { useHCaptcha } from '@pluperfect/hcaptcha'
import { useState, type FormEvent } from 'react'
import { ApiError, sendContactMessage } from '../api.ts'
import { Alert, type Notice } from '../components/Alert.tsx'

const SITE_KEY = import.meta.env.VITE_HCAPTCHA_SITE_KEY ?? ''

export function Contact() {
    const [name, setName] = useState('')
    const [email, setEmail] = useState('')
    const [subject, setSubject] = useState('')
    const [message, setMessage] = useState('')
    const [notice, setNotice] = useState<Notice | null>(null)
    const [errors, setErrors] = useState<Record<string, string | undefined>>({})
    const [sent, setSent] = useState(false)
    const [busy, setBusy] = useState(false)
    const execute = useHCaptcha(SITE_KEY)

    async function submit(event: FormEvent) {
        event.preventDefault()
        setBusy(true)
        setNotice(null)
        setErrors({})

        try {
            await sendContactMessage({
                name,
                email,
                subject,
                message,
                captchaToken: SITE_KEY === '' ? null : await execute(),
            })

            setSent(true)
        } catch (error) {
            if (error instanceof ApiError && error.status === 400) {
                setErrors({
                    name: error.forField('name'),
                    email: error.forField('email'),
                    subject: error.forField('subject'),
                    message: error.forField('message'),
                    captchaToken: error.forField('captchaToken'),
                })
                setNotice({ severity: 'error', message: 'Check the form and try again.' })
            } else {
                setNotice({
                    severity: 'error',
                    message:
                        error instanceof ApiError
                            ? error.message
                            : 'Could not reach the server. Try again shortly.',
                })
            }
        } finally {
            setBusy(false)
        }
    }

    if (sent) {
        return (
            <>
                <h1>Message sent</h1>
                <p>Thanks — a reply will come to {email}.</p>
            </>
        )
    }

    return (
        <>
            <h1>Contact</h1>
            <p>Questions, bug reports, and feature requests all land in the same inbox.</p>

            <Alert notice={notice} />

            <form className="form" onSubmit={(event) => void submit(event)}>
                <div className="field">
                    <label htmlFor="name">Your name</label>
                    <input
                        id="name"
                        type="text"
                        autoComplete="name"
                        required
                        maxLength={100}
                        value={name}
                        onChange={(event) => setName(event.target.value)}
                    />
                    {errors.name && <span className="error">{errors.name}</span>}
                </div>

                <div className="field">
                    <label htmlFor="email">Your email address</label>
                    <input
                        id="email"
                        type="email"
                        autoComplete="email"
                        required
                        value={email}
                        onChange={(event) => setEmail(event.target.value)}
                    />
                    <span className="hint">Only used to reply to you.</span>
                    {errors.email && <span className="error">{errors.email}</span>}
                </div>

                <div className="field">
                    <label htmlFor="subject">Subject</label>
                    <input
                        id="subject"
                        type="text"
                        required
                        maxLength={150}
                        value={subject}
                        onChange={(event) => setSubject(event.target.value)}
                    />
                    {errors.subject && <span className="error">{errors.subject}</span>}
                </div>

                <div className="field">
                    <label htmlFor="message">Message</label>
                    <textarea
                        id="message"
                        rows={8}
                        required
                        maxLength={5000}
                        value={message}
                        onChange={(event) => setMessage(event.target.value)}
                    />
                    {errors.message && <span className="error">{errors.message}</span>}
                </div>

                {errors.captchaToken && <p className="error">{errors.captchaToken}</p>}

                <div className="form-actions">
                    <button type="submit" className="button" disabled={busy}>
                        {busy ? 'Sending…' : 'Send'}
                    </button>
                </div>
            </form>
        </>
    )
}
