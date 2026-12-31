import { ALLOWED_ELEMENTS, safeUrl } from './markdown.ts'

/*
 * safeUrl is the guard between a stranger's description and whoever opens the page, so the cases
 * here are the attacks rather than a sample of ordinary links.
 */
describe('safeUrl', () => {
    it.each([
        'https://scryfall.com/card/neo/1',
        'http://example.com',
        'mailto:someone@example.com',
        '/collections/4',
        'collections/4',
    ])('keeps %s', (url) => {
        expect(safeUrl(url)).toBe(url)
    })

    it.each([
        'javascript:alert(1)',
        'JavaScript:alert(1)',
        'data:text/html,<script>alert(1)</script>',
        'vbscript:msgbox(1)',
        'file:///etc/passwd',
    ])('refuses %s', (url) => {
        expect(safeUrl(url)).toBe('')
    })

    // ⚠ The reason the control-character check runs before parsing: a browser strips these from the
    // scheme, so `java\tscript:` navigates while a naive protocol check sees something harmless.
    it.each([
        ['a tab', 'java\tscript:alert(1)'],
        ['a newline', 'java\nscript:alert(1)'],
        ['a carriage return', 'java\rscript:alert(1)'],
        ['a null byte', 'java\u0000script:alert(1)'],
        ['a leading space', ' javascript:alert(1)'],
    ])('refuses javascript smuggled past a protocol check with %s', (_name, url) => {
        expect(safeUrl(url)).toBe('')
    })

    it('refuses a url that does not parse', () => {
        expect(safeUrl('http://')).toBe('')
    })
})

describe('the element allowlist', () => {
    it('carries del, which is what makes ~~struck~~ render', () => {
        expect(ALLOWED_ELEMENTS).toContain('del')
    })

    // An allowlist is only a guard while the dangerous names are absent from it.
    it.each(['script', 'style', 'iframe', 'object', 'embed', 'img', 'form', 'input', 'link'])(
        'does not carry %s',
        (element) => {
            expect(ALLOWED_ELEMENTS).not.toContain(element)
        },
    )
})
