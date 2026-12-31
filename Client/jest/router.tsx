// A stand-in for react-router in unit tests: Jest cannot load its ES-module-only build.
import type { ReactNode } from 'react'

export const navigate = jest.fn()

export const routerState = {
    params: {} as Record<string, string>,
    pathname: '/',
    search: new URLSearchParams(),
}

/** Puts the router back to a visitor on the home page with no query. */
export const resetRouter = () => {
    navigate.mockClear()
    routerState.params = {}
    routerState.pathname = '/'
    routerState.search = new URLSearchParams()
}

type LinkProps = {
    to: string
    children: ReactNode
    className?: string | ((state: { isActive: boolean }) => string)
    end?: boolean
    role?: string
    title?: string
    'aria-current'?: 'page'
    'aria-label'?: string
}

// NavLink sets aria-current itself when it matches the address, which is where the real one marks
// the current page; end narrows the match to the whole path, as react-router does.
const link = ({
    to, children, className, end, role, title,
    'aria-current': current, 'aria-label': label,
}: LinkProps) => {
    const active = end === false || to === '/'
        ? routerState.pathname === to
        : routerState.pathname === to || routerState.pathname.startsWith(to + '/')

    return (
        <a
            href={to}
            role={role}
            title={title}
            aria-current={current ?? (active ? 'page' : undefined)}
            aria-label={label}
            className={typeof className === 'function' ? className({ isActive: active }) : className}
        >
            {children}
        </a>
    )
}

export const reactRouterMock = () => ({
    Link: link,
    NavLink: link,
    Outlet: () => null,
    Navigate: ({ to }: { to: string }) => {
        navigate(to)
        return null
    },
    useNavigate: () => navigate,
    useParams: () => routerState.params,
    useLocation: () => ({ pathname: routerState.pathname, hash: '', search: '', state: null }),
    useSearchParams: () => [routerState.search, jest.fn()],
})
