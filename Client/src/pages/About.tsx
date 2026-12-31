import { AIMS, ATTRIBUTIONS, LEAD, PENDING_AIMS, REPOSITORY, SCRYFALL_API } from '../content/about.ts'
import type { Entry } from '../content/content.ts'

function Aim({ aim }: { aim: Entry }) {
    return (
        <li data-pending={aim.pending === undefined ? undefined : ''}>
            {aim.text}
            {aim.pending !== undefined && (
                <span className="pending-why">Not shipped — {aim.pending}</span>
            )}
        </li>
    )
}

export function About() {
    return (
        <>
            <h1>Powerful features at no cost</h1>
            <p>{LEAD}</p>

            <h2>What Forty Life provides</h2>
            <ul className="aims">
                {AIMS.map((aim) => (
                    <Aim key={aim.text} aim={aim} />
                ))}
            </ul>

            {/* Empty in production: the module these come from is dropped from the bundle. */}
            {PENDING_AIMS.length > 0 && (
                <>
                    <h2>Not shipped yet</h2>
                    <p className="muted">
                        Visible in development only, so an aim with nothing behind it cannot reach a
                        visitor as a promise.
                    </p>
                    <ul className="aims">
                        {PENDING_AIMS.map((aim) => (
                            <Aim key={aim.text} aim={aim} />
                        ))}
                    </ul>
                </>
            )}

            <p>
                Card data comes from the <a href={SCRYFALL_API}>Scryfall API</a>, and the code is{' '}
                <a href={REPOSITORY}>open source on GitHub</a>.
            </p>

            <h2>Built on other people's work</h2>
            <dl className="attributions">
                {ATTRIBUTIONS.map((credit) => (
                    <div key={credit.name}>
                        <dt>
                            <a href={credit.url} target="_blank" rel="noreferrer noopener">
                                {credit.name}
                            </a>
                        </dt>
                        <dd>{credit.note}</dd>
                    </div>
                ))}
            </dl>
        </>
    )
}
