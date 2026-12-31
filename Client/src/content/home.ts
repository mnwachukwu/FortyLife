import type { Entry } from './content.ts'

/**
 * The old Index.cshtml's lead paragraph, kept word for word. Split where the repository link sits,
 * rather than stored whole and cut apart at render time.
 */
export const LEAD_BEFORE_LINK = 'Forty Life is a free and '

export const LEAD_AFTER_LINK =
    ' Magic: The Gathering collection web application for building and tracking your decks and '
    + 'collections using powerful features backed by the most up to date card information.'

export const REPOSITORY = 'https://github.com/mnwachukwu/FortyLife'

/**
 * What changed, newest first.
 *
 * ⚠ Data rather than markup. The old Index.cshtml hard-coded this list and carried a note reading
 * "(This section is hard-coded HTML so don't kill us if it isn't up to date!)" beside a date that
 * had been stale for seven years. A date computed from the newest entry cannot drift from it.
 */
export interface Release {
    on: string
    changes: Entry[]
}

export const RELEASES: Release[] = [
    {
        on: '2026-12-31',
        changes: [
            { text: 'Rebuilt as a React client on a .NET 10 API.' },
            { text: 'Card search, card pages, spoilers by set, collections, and a card-by-card deck builder.' },
            { text: 'Deck legality checking across eleven formats, Commander first.' },
            { text: 'Accounts, email confirmation, and password reset.' },
        ],
    },
    {
        on: '2019-03-27',
        changes: [
            { text: 'Implemented account registration complete with email activation.' },
            { text: 'Collection creation is now possible!' },
            { text: 'Locally caching Scryfall and TCGPlayer data for faster data queries.' },
            { text: 'Several bugs have been fixed since initial release.' },
        ],
    },
]
