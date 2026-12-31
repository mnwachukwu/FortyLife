import type { Entry } from './content.ts'

/*
 * Aims nothing has been built for yet.
 *
 * ⚠ This module is imported only behind `import.meta.env.PROD`, which Vite folds to a constant, so
 * a production build drops the whole file rather than shipping these strings in the bundle where
 * anyone reading it would find a promise nobody is keeping. Keep it that way: referencing anything
 * here unconditionally puts it back in the bundle.
 */
export const PENDING: readonly Entry[] = [
    {
        text: 'Choose whether a public list accepts comments and votes.',
        pending: 'There are no comment or vote tables in the data model.',
    },
    {
        text: 'Light-weight list editing tools, so maintaining a list stays quick.',
        pending: 'The deck builder is the last phase of the rewrite and is not started.',
    },
    {
        text: 'A deck editor with particular attention paid to EDH and Commander lists, while handling any format.',
        pending: 'The deck builder is the last phase of the rewrite and is not started.',
    },
    {
        text: 'Card pricing from TCGplayer.',
        pending: 'The pricing code is built, but this installation has no TCGplayer keys.',
    },
    {
        text: 'A companion mobile app for managing lists on the go, with image recognition for adding cards quickly.',
        pending: 'No mobile app is planned in any phase of the rewrite.',
    },
]
