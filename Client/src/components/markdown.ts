/** The only schemes a link in user-authored text may use. */
const ALLOWED_SCHEMES = ['http:', 'https:', 'mailto:']

/**
 * A link's href, or an empty string when its scheme is not one a visitor should be sent to.
 *
 * ⚠ `javascript:` is the reason this exists, and `data:` is the other one — a data URL can carry a
 * whole HTML document, so a link to one runs script on a page that merely rendered somebody's
 * description. An empty href renders a dead link rather than a dangerous one.
 *
 * A relative URL is kept: it cannot leave the site, and `new URL` resolves it against the page.
 */
export function safeUrl(url: string): string {
    // Rejected before parsing: a control character or whitespace inside the scheme is how
    // `java\tscript:` gets past a check that only looks at the resolved protocol. Matching control
    // characters is the entire point here, so the rule against it is off for this line only.
    // oxlint-disable-next-line no-control-regex
    if (/[\u0000-\u0020]/.test(url.split(':')[0] ?? '')) {
        return ''
    }

    let parsed: URL

    try {
        parsed = new URL(url, 'https://forty.life')
    } catch {
        return ''
    }

    return ALLOWED_SCHEMES.includes(parsed.protocol) ? url : ''
}

/**
 * The elements a description may produce.
 *
 * An allowlist, not a denylist. The MVC site stripped `<script>` and `<style>` and passed everything
 * else to `@Html.Raw`, which is why an `onerror` attribute went straight through.
 */
export const ALLOWED_ELEMENTS = [
    'p',
    'br',
    'strong',
    'em',
    'del',
    'blockquote',
    'ul',
    'ol',
    'li',
    'code',
    'pre',
    'a',
    'hr',
    'h1',
    'h2',
    'h3',
    'h4',
    'h5',
    'h6',
]
