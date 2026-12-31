import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describeDeck, type DeckCardFacts, type DeckStatistics } from './deck.ts'

/**
 * The client half of the shared statistics fixture.
 *
 * ⚠ `FortyLife.Application.Tests/SharedStatisticsFixtureTests.cs` reads the same file and asserts the
 * same numbers. Two implementations of one piece of arithmetic drift silently otherwise, so a new
 * case goes in the fixture rather than in either suite.
 */
interface FixtureCase {
    name: string
    cards: DeckCardFacts[]
    expected: DeckStatistics
}

// Three levels up from src/components to the repository root: the fixture is shared with the server,
// so it cannot live under either project.
const FIXTURE = join(__dirname, '..', '..', '..', 'fixtures', 'deck-statistics.json')

const cases: FixtureCase[] = (
    JSON.parse(readFileSync(FIXTURE, 'utf8')) as { cases: FixtureCase[] }
).cases

describe('the shared deck statistics fixture', () => {
    it('is reachable and holds cases', () => {
        expect(cases.length).toBeGreaterThan(0)
    })

    it.each(cases.map((one) => [one.name, one] as const))('describes %s as it says', (_name, one) => {
        // The fixture's keys are the client's own field names, so the whole answer compares at once.
        // A per-field assertion would report the first mismatch and hide the rest.
        expect(describeDeck(one.cards)).toEqual(one.expected)
    })
})

const land = (count: number): DeckCardFacts =>
    ({ count, colors: [], typeLine: 'Basic Land — Forest', cmc: 0 })

const spell = (cmc: number, count = 1): DeckCardFacts =>
    ({ count, colors: ['U'], typeLine: 'Instant', cmc })

describe('the half-to-even rounding the fixture pins', () => {
    // ⚠ JavaScript's Math.round would put 0.5 in bucket 1 and 2.5 in bucket 3. .NET's Math.Round
    // sends each to the even neighbour, and the server's copy of this arithmetic is .NET's.
    it.each([
        [0.5, 0],
        [1.5, 2],
        [2.5, 2],
        [3.5, 4],
    ])('puts a mana value of %s in bucket %s, as .NET does', (cmc, bucket) => {
        expect(describeDeck([spell(cmc)]).curve).toEqual([{ cmc: bucket, count: 1 }])
    })

    it('leaves lands out of the average and the curve', () => {
        const stats = describeDeck([land(10), spell(4)])

        expect(stats.cardCount).toBe(11)
        expect(stats.averageCmc).toBe(4)
        expect(stats.curve).toEqual([{ cmc: 4, count: 1 }])
    })

    it('reports nothing rather than dividing by zero for an all-land deck', () => {
        const stats = describeDeck([land(40)])

        expect(stats.cardCount).toBe(40)
        expect(stats.averageCmc).toBe(0)
        expect(stats.curve).toEqual([])
        expect(stats.cardTypes.land).toBe(100)
    })

    it('counts copies rather than lines', () => {
        expect(describeDeck([spell(2, 4)]).cardCount).toBe(4)
    })
})
