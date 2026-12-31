import { useEffect, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { confirmEmail } from '../api.ts'

type Outcome = 'working' | 'confirmed' | 'failed' | 'missing'

export function ConfirmEmail() {
    const [params] = useSearchParams()
    const code = params.get('code')
    const [outcome, setOutcome] = useState<Outcome>(code === null ? 'missing' : 'working')

    // ⚠ StrictMode mounts twice in development; without this the code is spent, then spent again.
    // The second attempt would succeed anyway — confirming twice is not an error — but a reset link
    // under the same pattern would not, so the guard is the habit.
    const sent = useRef(false)

    useEffect(() => {
        if (code === null || sent.current) return
        sent.current = true

        confirmEmail(code).then(
            () => setOutcome('confirmed'),
            () => setOutcome('failed'),
        )
    }, [code])

    if (outcome === 'working') {
        return <p>Confirming your address…</p>
    }

    if (outcome === 'confirmed') {
        return (
            <>
                <h1>Address confirmed</h1>
                <p>
                    That is everything. <Link to="/sign-in">Sign in</Link> whenever you are ready.
                </p>
            </>
        )
    }

    return (
        <>
            <h1>That link did not work</h1>
            <p>
                Confirmation links last seven days, and a mail client sometimes breaks a long link
                across lines. Signing in will offer to send a fresh one.
            </p>
            <p>
                <Link to="/sign-in">Go to signing in</Link>
            </p>
        </>
    )
}
