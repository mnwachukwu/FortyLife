import { Link } from 'react-router-dom'

export function NotFound() {
    return (
        <>
            <h1>That page is not here</h1>
            <p>
                The link may be from an older version of the site. <Link to="/">Start from the top</Link>.
            </p>
        </>
    )
}
