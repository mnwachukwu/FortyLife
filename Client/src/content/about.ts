import { PENDING } from './about.pending.ts'
import type { Entry } from './content.ts'

export const LEAD =
    'A project born out of frustration with the availability of similar applications, Forty Life is a Magic: The Gathering collection app that aims to bring together the best features of those other applications while leaving out what makes them a chore to use. You should not have to pay to settle for a collection manager with only some of what you want, and you should not have to bounce between several apps to manage a collection.'

/*
 * ⚠ Two things from the MVC page are deliberately gone rather than pending.
 *
 * - Card suggestions, and the "Maybe" category for suggestions received: the suggestion feature is
 *   cut, so it is not an aim either.
 * - "hosted on a dedicated GitLab instance": it is GitHub, which that sentence's own link said.
 */
export const AIMS: readonly Entry[] = [
    {
        text: 'No ads, and no requests to ad servers. Pages are not laid out around advertising, and nothing here will nag you about an ad-blocker.',
    },
    {
        text: 'Free accounts for all of your deck and collection data. There are no "pro" accounts, no premium subscriptions, and no paid features — every feature is available to everyone at no cost.',
    },
    {
        text: 'Unlimited lists, for decks and collections alike. Collections are useful for tracking a trade binder or a cube.',
    },
    {
        text: 'Make a list public to get advice on it, or keep it private for your own use.',
    },
    {
        text: "Card search using Scryfall's own query syntax, so adding cards to a deck or collection is quick.",
    },
    {
        text: 'Card data is retrieved from the Scryfall API and cached, so Forty Life stays current with the most recent printings and spoilers.',
    },
    {
        // Ships rather than pending: it is planned, as its own app, so it is not a promise with
        // nothing behind it.
        text: 'A companion mobile app for managing lists on the go, with image recognition for adding cards quickly. It is planned as a separate app rather than as part of Forty Life itself.',
    },
    {
        text: 'An open-source code base, so anyone can help make this the best Magic: The Gathering collection tracker available.',
    },
]

/**
 * The aims not yet built, for a development build only.
 *
 * ⚠ The condition is what keeps `about.pending.ts` out of the bundle: Vite folds
 * `import.meta.env.PROD` to `true`, the branch becomes unreachable, and the import is dropped.
 */
export const PENDING_AIMS: readonly Entry[] = import.meta.env.PROD ? [] : PENDING

export const SCRYFALL_API = 'https://scryfall.com/docs/api'
export const REPOSITORY = 'https://github.com/mnwachukwu/FortyLife'

/** @param note Written in the second person, addressed to the project rather than about it. */
export interface Attribution {
    name: string
    url: string
    note: string
}

/**
 * Who Forty Life is built on. Carried over from the old README's Attributions, which these replace.
 *
 * ⚠ Mana and Keyrune are Andrew Gioia's, and they are taken from his packages rather than vendored,
 * so the credit names him and not just the fonts.
 */
export const ATTRIBUTIONS: readonly Attribution[] = [
    {
        name: 'Scryfall',
        url: 'https://scryfall.com/docs/api',
        note: 'Every card, printing, ruling, and legality here comes from Scryfall, which provides its API freely. Forty Life would not exist without it.',
    },
    {
        name: 'TCGplayer',
        url: 'https://www.tcgplayer.com/',
        note: 'Card prices.',
    },
    {
        name: 'Mana, by Andrew Gioia',
        url: 'https://mana.andrewgioia.com/',
        note: 'The mana symbols, set in a font, so a mana cost is text rather than a row of images. Still actively maintained.',
    },
    {
        name: 'Keyrune, by Andrew Gioia',
        url: 'https://keyrune.andrewgioia.com/',
        note: 'The set symbols, in the same way, including the rarity colors. Also still actively maintained.',
    },
]
