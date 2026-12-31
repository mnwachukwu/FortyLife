import { Link } from 'react-router-dom'
import { LEAD_AFTER_LINK, LEAD_BEFORE_LINK, REPOSITORY } from '../content/home.ts'
import { useSession } from '../session.tsx'

export function Home() {
    const { me, loading } = useSession()

    return (
        <>
            <h1>Forty Life</h1>
            <p className="lead">
                {LEAD_BEFORE_LINK}
                <a href={REPOSITORY} target="_blank" rel="noreferrer noopener">
                    open-source
                </a>
                {LEAD_AFTER_LINK}
            </p>

            {/* `loading` keeps the buttons from flashing for someone who is already signed in. */}
            {!loading && !me.signedIn && (
                <p className="home-actions">
                    <Link to="/register" className="button">
                        Get started »
                    </Link>{' '}
                    <Link to="/about" className="button secondary">
                        Learn more »
                    </Link>
                </p>
            )}
        </>
    )
}
