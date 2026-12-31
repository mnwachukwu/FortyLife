import { Link } from 'react-router-dom'

/** What the Markdown renderer actually follows: CommonMark plus GitHub's extensions. */
const GFM_SPEC = 'https://github.github.com/gfm/'

export function Help() {
    return (
        <>
            <h1>Help</h1>

            <h2>Describing a collection or a deck</h2>
            <p>
                Description fields accept{' '}
                <a href={GFM_SPEC} target="_blank" rel="noreferrer noopener">
                    GitHub Flavored Markdown
                </a>
                . Headings, bold, italics, lists, block quotes, code, horizontal rules, and links to
                http, https, or mailto addresses all render. Surrounding text with{' '}
                <code>~~</code> strikes it <del>through</del>.
            </p>
            <p>
                {/* The old help page said raw HTML worked and told readers to use it at their own
                    risk. It is now refused outright, and saying so is the point: somebody who read
                    the old page will otherwise wonder why their markup came out as text. */}
                Raw HTML is <strong>not</strong> accepted, and it used to be. Tags you type appear as
                text rather than markup. The old site stripped only <code>&lt;script&gt;</code> and{' '}
                <code>&lt;style&gt;</code> and let everything else through, which meant an image tag
                with an error handler on it ran whatever it liked on anyone who opened your page.
                Anything a description legitimately needs, Markdown already does.
            </p>

            <h2>Listing cards</h2>
            <p>
                One card per line, in the format{' '}
                <code>4x Card Name (SETCODE) *F* *CMDR*</code>. Everything but the name is optional.
            </p>
            <ul>
                <li>
                    <strong>Count.</strong> <code>4x</code>, <code>4X</code>, and <code>4*</code> all
                    work, and so does a bare <code>4</code> — which is what Magic Online and MTG
                    Arena deck exports write, so their lists paste straight in. No count means one
                    copy.
                </li>
                <li>
                    <strong>Set.</strong> <code>(SETCODE)</code> in parentheses asks for that
                    printing. Without it you get the most recent one.
                </li>
                <li>
                    <strong>Foil.</strong> <code>*F*</code> marks the card as foil.
                </li>
                <li>
                    <strong>Commander.</strong> <code>*CMDR*</code> marks the card as your commander.
                </li>
                <li>
                    <strong>Double-faced cards.</strong> Write both faces as{' '}
                    <code>Front Name // Back Name</code>. The spaces around the slashes matter.
                </li>
            </ul>
            <p>
                A line naming a card that does not exist is reported back to you rather than dropped,
                so a typo is visible instead of silent.
            </p>

            <h2>Elsewhere</h2>
            <p>
                <Link to="/about">About</Link> covers what Forty Life is for and what it is built on.
            </p>
        </>
    )
}
