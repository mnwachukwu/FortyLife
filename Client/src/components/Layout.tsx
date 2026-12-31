import { useEffect, useState } from 'react'
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { useSession } from '../session.tsx'

/**
 * Client-side navigation does not reset scroll on its own. A fragment link is excluded because the
 * browser is already handling it.
 */
function ScrollToTop() {
    const { pathname, hash } = useLocation()

    useEffect(() => {
        if (hash) return
        window.scrollTo({ top: 0, behavior: 'auto' })
    }, [pathname, hash])

    return null
}

const NAV = [
    { to: '/cards', label: 'Cards' },
    { to: '/spoilers', label: 'Spoilers' },
    { to: '/collections', label: 'Collections' },
    { to: '/decks', label: 'Decks' },
    { to: '/about', label: 'About' },
]

export function Layout() {
    const [menuOpen, setMenuOpen] = useState(false)
    const { pathname } = useLocation()
    const { me, loading, signOut } = useSession()
    const navigate = useNavigate()

    // Navigating with the menu open leaves it covering the page it just went to.
    useEffect(() => setMenuOpen(false), [pathname])

    async function leave() {
        await signOut()
        void navigate('/')
    }

    return (
        <>
            <ScrollToTop />

            <a className="skip" href="#main">
                Skip to content
            </a>

            <header className="site-header">
                <div className="wrap">
                    <NavLink to="/" className="brand">
                        <img
                            src="/images/CommanderSetIconMythicRare.png"
                            width={30}
                            height={30}
                            alt=""
                        />
                        Forty Life
                    </NavLink>

                    <nav
                        className="nav"
                        id="site-nav"
                        aria-label="Main"
                        data-open={menuOpen ? '' : undefined}
                    >
                        {NAV.map((item) => (
                            <NavLink
                                key={item.to}
                                to={item.to}
                                className={({ isActive }) => (isActive ? 'is-active' : '')}
                            >
                                {item.label}
                            </NavLink>
                        ))}

                        {/* Hidden until the session is known, so the header does not flash "Sign in"
                            at somebody who is already signed in. */}
                        {!loading &&
                            (me.signedIn ? (
                                <>
                                    <NavLink
                                        to="/account"
                                        className={({ isActive }) => (isActive ? 'is-active' : '')}
                                    >
                                        {me.displayName ?? me.email}
                                    </NavLink>
                                    <button type="button" className="button secondary" onClick={() => void leave()}>
                                        Sign out
                                    </button>
                                </>
                            ) : (
                                <>
                                    <NavLink
                                        to="/sign-in"
                                        className={({ isActive }) => (isActive ? 'is-active' : '')}
                                    >
                                        Sign in
                                    </NavLink>
                                    <NavLink to="/register" className="button">
                                        Register
                                    </NavLink>
                                </>
                            ))}
                    </nav>

                    <div className="header-actions">
                        {/* The old site put Help here too — an oi-question-mark in _LoginPartial,
                            beside the account controls rather than in the nav row. Kept out of NAV
                            deliberately: a sixth link would push the collapse width up again, and
                            this way it is reachable at every width. */}
                        <NavLink
                            to="/help"
                            className={({ isActive }) =>
                                isActive ? 'header-icon is-active' : 'header-icon'
                            }
                            title="Need help?"
                        >
                            <span className="sr-only">Help</span>
                            <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
                                <circle cx="12" cy="12" r="9" fill="none" stroke="currentColor" strokeWidth="2" />
                                <path
                                    d="M9.3 9a2.8 2.8 0 1 1 3.7 2.7c-.6.2-1 .8-1 1.5v.4"
                                    fill="none"
                                    stroke="currentColor"
                                    strokeWidth="2"
                                    strokeLinecap="round"
                                />
                                <circle cx="12" cy="17" r="1.1" fill="currentColor" />
                            </svg>
                        </NavLink>

                        <button
                            type="button"
                            className="nav-toggle"
                            onClick={() => setMenuOpen((value) => !value)}
                            aria-expanded={menuOpen}
                            aria-controls="site-nav"
                        >
                            <span className="sr-only">{menuOpen ? 'Close menu' : 'Open menu'}</span>
                            <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
                                <path
                                    d={menuOpen ? 'M5 5l14 14M19 5L5 19' : 'M4 7h16M4 12h16M4 17h16'}
                                    fill="none"
                                    stroke="currentColor"
                                    strokeWidth="2"
                                    strokeLinecap="round"
                                />
                            </svg>
                        </button>
                    </div>
                </div>
            </header>

            <main id="main">
                <div className="wrap">
                    <Outlet />
                </div>
            </main>

            <footer className="site-footer">
                <div className="wrap">
                    <span>© 2017–{new Date().getFullYear()} Forty Life.</span>
                    <span>
                        Card images and names are © Wizards of the Coast. Forty Life is unaffiliated.
                    </span>
                </div>
            </footer>
        </>
    )
}
