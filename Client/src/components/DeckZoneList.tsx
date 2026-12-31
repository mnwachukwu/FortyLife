import { DeckZone, ZONE_ORDER } from './deck.ts'
import type { DeckCardInput } from '../api.ts'

interface Props {
    zone: DeckZone
    label: string
    cards: readonly DeckCardInput[]
    /** Index into the builder's full card list, so a row knows which entry it edits. */
    indexOf: (card: DeckCardInput) => number
    onCount: (index: number, count: number) => void
    onMove: (index: number, zone: DeckZone) => void
    onRemove: (index: number) => void
    onDropCard: (zone: DeckZone) => void
    onDragCard: (index: number) => void
    readOnly: boolean
}

export function DeckZoneList({
    zone,
    label,
    cards,
    indexOf,
    onCount,
    onMove,
    onRemove,
    onDropCard,
    onDragCard,
    readOnly,
}: Props) {
    const count = cards.reduce((sum, card) => sum + card.count, 0)

    return (
        <section
            className="deck-zone"
            // ⚠ Dropping needs preventDefault on dragover as well: without it the browser refuses the
            // drop and nothing fires.
            onDragOver={(event) => {
                if (!readOnly) event.preventDefault()
            }}
            onDrop={(event) => {
                if (readOnly) return

                event.preventDefault()
                onDropCard(zone)
            }}
        >
            <h3>
                {label} <span className="result-meta">{count}</span>
            </h3>

            {cards.length === 0 ? (
                <p className="muted">Nothing here.</p>
            ) : (
                <ul className="deck-cards">
                    {cards.map((card) => {
                        const index = indexOf(card)

                        return (
                            <li
                                key={`${card.name}|${card.setCode ?? ''}|${card.foil ? 'f' : ''}`}
                                draggable={!readOnly}
                                onDragStart={() => onDragCard(index)}
                            >
                                {readOnly ? (
                                    <span className="deck-count">{card.count}</span>
                                ) : (
                                    <input
                                        className="deck-count"
                                        type="number"
                                        min={1}
                                        max={99}
                                        value={card.count}
                                        aria-label={`Copies of ${card.name}`}
                                        onChange={(event) =>
                                            onCount(index, Number(event.target.value))
                                        }
                                    />
                                )}

                                <span className="deck-card-name">{card.name}</span>

                                {card.setCode !== null && (
                                    <span className="result-meta">{card.setCode.toUpperCase()}</span>
                                )}

                                {!readOnly && (
                                    <>
                                        {/* Drag alone is unusable without a mouse, so every row also
                                            carries a menu that does the same thing. */}
                                        <select
                                            className="deck-move"
                                            value=""
                                            aria-label={`Move ${card.name} to another zone`}
                                            onChange={(event) => {
                                                if (event.target.value === '') return

                                                onMove(index, Number(event.target.value) as DeckZone)
                                            }}
                                        >
                                            <option value="">Move to…</option>
                                            {ZONE_ORDER.filter((other) => other.zone !== zone).map(
                                                (other) => (
                                                    <option key={other.zone} value={other.zone}>
                                                        {other.label}
                                                    </option>
                                                ),
                                            )}
                                        </select>

                                        <button
                                            type="button"
                                            className="deck-remove"
                                            aria-label={`Remove ${card.name}`}
                                            onClick={() => onRemove(index)}
                                        >
                                            ×
                                        </button>
                                    </>
                                )}
                            </li>
                        )
                    })}
                </ul>
            )}
        </section>
    )
}
