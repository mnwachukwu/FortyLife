import type { DeckLegality } from '../api.ts'
import type { DeckStatistics } from './deck.ts'

const COLORS: readonly { key: keyof DeckStatistics['colors']; label: string; symbol: string }[] = [
    { key: 'white', label: 'White', symbol: 'ms-w' },
    { key: 'blue', label: 'Blue', symbol: 'ms-u' },
    { key: 'black', label: 'Black', symbol: 'ms-b' },
    { key: 'red', label: 'Red', symbol: 'ms-r' },
    { key: 'green', label: 'Green', symbol: 'ms-g' },
]

const TYPES: readonly { key: keyof DeckStatistics['cardTypes']; label: string }[] = [
    { key: 'creature', label: 'Creatures' },
    { key: 'artifact', label: 'Artifacts' },
    { key: 'enchantment', label: 'Enchantments' },
    { key: 'instant', label: 'Instants' },
    { key: 'sorcery', label: 'Sorceries' },
    { key: 'planeswalker', label: 'Planeswalkers' },
    { key: 'land', label: 'Lands' },
]

export function DeckStats({
    stats,
    legality,
}: {
    stats: DeckStatistics
    legality: DeckLegality | null
}) {
    const tallest = stats.curve.reduce((most, bucket) => Math.max(most, bucket.count), 0)

    return (
        <section className="deck-stats">
            <h3>Statistics</h3>

            <p className="result-meta">
                {stats.cardCount.toLocaleString()} cards · average mana value (converted mana
                cost) {stats.averageCmc.toFixed(2)}
            </p>

            <h4>Colors</h4>
            <ul className="deck-shares">
                {COLORS.map((color) => (
                    <li key={color.key}>
                        <i className={`ms ${color.symbol} ms-cost`} aria-hidden="true" />
                        <span className="sr-only">{color.label}</span>
                        <span className="deck-bar">
                            <span style={{ width: `${Math.min(stats.colors[color.key], 100)}%` }} />
                        </span>
                        <span className="result-meta">{stats.colors[color.key].toFixed(1)}%</span>
                    </li>
                ))}
            </ul>

            <h4>Card types</h4>
            <ul className="deck-shares">
                {TYPES.map((type) => (
                    <li key={type.key}>
                        <span className="deck-share-label">{type.label}</span>
                        <span className="deck-bar">
                            <span
                                style={{ width: `${Math.min(stats.cardTypes[type.key], 100)}%` }}
                            />
                        </span>
                        <span className="result-meta">{stats.cardTypes[type.key].toFixed(1)}%</span>
                    </li>
                ))}
            </ul>

            <h4>Mana curve</h4>
            {stats.curve.length === 0 ? (
                <p className="muted">No spells yet.</p>
            ) : (
                <ul className="deck-curve">
                    {stats.curve.map((bucket) => (
                        <li key={bucket.cmc}>
                            <span
                                className="deck-curve-bar"
                                style={{ height: `${(bucket.count / tallest) * 100}%` }}
                            />
                            <span className="deck-curve-count">{bucket.count}</span>
                            <span className="deck-curve-cmc">{bucket.cmc}</span>
                        </li>
                    ))}
                </ul>
            )}

            <h4>Legality</h4>
            {legality === null ? (
                <p className="muted">Checking…</p>
            ) : legality.isLegal ? (
                <p className="legality legal">Legal in {legality.format}.</p>
            ) : (
                <ul className="deck-violations">
                    {legality.violations.map((violation) => (
                        <li key={`${violation.cardName}|${violation.reason}`}>
                            {violation.cardName !== '' && <strong>{violation.cardName}: </strong>}
                            {violation.reason}
                        </li>
                    ))}
                </ul>
            )}
        </section>
    )
}
