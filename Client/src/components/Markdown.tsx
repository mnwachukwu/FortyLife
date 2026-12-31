import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { ALLOWED_ELEMENTS, safeUrl } from './markdown.ts'

/**
 * User-authored Markdown, rendered to React elements.
 *
 * ⚠ **Nothing here ever produces an HTML string.** `react-markdown` builds elements directly, and
 * `rehype-raw` is deliberately not installed, so raw HTML in the source is text rather than markup.
 * `react/no-danger` is an oxlint error in this project so the shortcut cannot be taken later.
 *
 * ⚠ Do not follow `Compass.Site/src/components/Markdown.tsx`, which uses `dangerouslySetInnerHTML`
 * correctly — its input is the site's own content. This input is a stranger's.
 */
export function Markdown({ source }: { source: string }) {
    if (source.trim() === '') {
        return null
    }

    return (
        <div className="markdown">
            <ReactMarkdown
                // ⚠ What makes `~~struck~~` render as `del`, which the old help page documented and
                // ALLOWED_ELEMENTS already expected. Without it the tildes are literal text.
                //
                // GFM also brings tables, task lists, and footnotes. Their elements are not in the
                // allowlist, so a table renders as its cell text rather than a grid — deliberate,
                // since a description is prose.
                remarkPlugins={[remarkGfm]}
                allowedElements={ALLOWED_ELEMENTS}
                // Keeps the text of a disallowed element rather than dropping it silently: an image
                // somebody typed should read as its alt text, not vanish.
                unwrapDisallowed
                urlTransform={safeUrl}
                components={{
                    // Someone else's link leaves the site, and must not hand the new tab a window
                    // handle back to this one.
                    a: ({ children, ...props }) => (
                        <a {...props} target="_blank" rel="noreferrer noopener nofollow ugc">
                            {children}
                        </a>
                    ),
                }}
            >
                {source}
            </ReactMarkdown>
        </div>
    )
}
