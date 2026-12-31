import { createAuthClient } from '@pluperfect/jwt'

const baseUrl = import.meta.env.VITE_API_URL

let signedOut: () => void = () => {}

/** Sets what happens when the session ends for good: a refresh was tried and refused. */
export function onSignedOut(listener: () => void) {
    signedOut = listener
}

// Holds no credential: the session is in HttpOnly cookies. It sends the CSRF header and refreshes
// an expired session once.
const authFetch = createAuthClient({ baseUrl, onSignedOut: () => signedOut() })

/** The API's address, for anything that shows it. */
export const apiUrl: string = baseUrl

export class ApiError extends Error {
    readonly status: number

    /** The field errors from a `ValidationProblemDetails`, keyed as the server named them. */
    readonly errors: Readonly<Record<string, string[]>>

    constructor(status: number, message: string, errors: Record<string, string[]> = {}) {
        super(message)
        this.status = status
        this.errors = errors
    }

    /** The first message for a field, matched case-insensitively — MVC camel-cases its keys. */
    forField(name: string): string | undefined {
        const key = Object.keys(this.errors).find((k) => k.toLowerCase() === name.toLowerCase())

        return key === undefined ? undefined : this.errors[key][0]
    }
}

// Only an answer that says it is JSON is read as JSON: a 202 or a 204 carries no body.
async function readAnswer<T>(response: Response): Promise<T> {
    const json = response.headers.get('content-type')?.includes('json')
        ? await response.json().catch(() => null)
        : null

    if (!response.ok) {
        const problem = json as
            | { detail?: string; title?: string; errors?: Record<string, string[]> }
            | null

        throw new ApiError(
            response.status,
            problem?.detail ?? problem?.title ?? `The request failed (${response.status}).`,
            problem?.errors ?? {},
        )
    }

    return (json ?? undefined) as T
}

const request = async <T>(path: string, init?: RequestInit): Promise<T> =>
    readAnswer<T>(await authFetch(path, init))

const send = <T>(path: string, body: unknown): Promise<T> =>
    request<T>(path, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
    })

/** Who is signed in. `signedIn` is false rather than the object being absent, so there is one shape. */
export interface Me {
    signedIn: boolean
    id: number | null
    email: string | null
    /** What the header shows. The address is the fallback, not the label. */
    displayName: string | null
    emailConfirmed: boolean
}

export const getMe = (): Promise<Me> => request<Me>('/auth/me')

/** Why a sign-in was refused. The server answers with one of these and nothing else. */
export type SignInRefusal = 'invalid' | 'lockedOut' | 'notConfirmed'

export interface SignInFailure {
    ok: false
    reason: SignInRefusal
}

export interface SignInSuccess {
    ok: true
    me: Me
}

/**
 * Signs in, or says why not.
 *
 * ⚠ A refusal is a 401 carrying `{ reason }` rather than a problem document, so it is read here
 * instead of becoming an `ApiError`. The three reasons are deliberately interchangeable to anyone
 * guessing: only `lockedOut` and `notConfirmed` name a real state, and both require the password to
 * have been right.
 */
export async function signIn(
    email: string,
    password: string,
    rememberMe: boolean,
): Promise<SignInSuccess | SignInFailure> {
    const response = await authFetch('/auth/login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email, password, rememberMe }),
    })

    if (response.status === 401) {
        const body = (await response.json().catch(() => null)) as { reason?: SignInRefusal } | null

        return { ok: false, reason: body?.reason ?? 'invalid' }
    }

    return { ok: true, me: await readAnswer<Me>(response) }
}

export const signOut = (): Promise<void> => send<void>('/auth/logout', {})

export interface Registration {
    email: string
    displayName: string
    password: string
    confirmPassword: string
    captchaToken: string | null
}

export const register = (registration: Registration): Promise<void> =>
    send<void>('/auth/register', registration)

export const confirmEmail = (code: string): Promise<void> => send<void>('/auth/confirm-email', { code })

export const resendConfirmation = (email: string): Promise<void> =>
    send<void>('/auth/resend-confirmation', { email })

export const forgotPassword = (email: string): Promise<void> =>
    send<void>('/auth/forgot-password', { email })

export const resetPassword = (
    code: string,
    password: string,
    confirmPassword: string,
): Promise<void> => send<void>('/auth/reset-password', { code, password, confirmPassword })

/*
 * Cards.
 *
 * ⚠ These mirror FortyLife.Cards.Card and its neighbours member for member, including the two
 * computed properties the server serializes: `isDoubleFaced` and `purchaseUri`.
 */

export interface CardImages {
    small: string | null
    normal: string | null
    large: string | null
    artCrop: string | null
}

export interface CardFace {
    name: string
    manaCost: string
    typeLine: string
    oracleText: string
    colors: string[]
    images: CardImages | null
    flavorText: string
    power: string | null
    toughness: string | null
    loyalty: string | null
    artist: string | null
}

export interface Card {
    scryfallId: string
    name: string
    setCode: string
    setName: string
    collectorNumber: string
    rarity: string
    manaCost: string
    cmc: number
    typeLine: string
    oracleText: string
    colors: string[]
    colorIdentity: string[]
    legalities: Record<string, string>
    faces: CardFace[]
    images: CardImages | null
    tcgPlayerId: number | null
    releasedAt: string | null
    flavorText: string
    power: string | null
    toughness: string | null
    loyalty: string | null
    artist: string | null
    /** Scryfall's reserved-list flag. */
    reserved: boolean
    isDoubleFaced: boolean
    purchaseUri: string | null
}

/** Mirrors FortyLife.Cards.CardRuling. */
export interface CardRuling {
    /** "wotc" or "scryfall". */
    source: string
    publishedAt: string | null
    comment: string
}

/** Mirrors FortyLife.Api.Controllers.CardPrinting. */
export interface CardPrinting {
    scryfallId: string
    setCode: string
    setName: string
    collectorNumber: string
    rarity: string
    releasedAt: string | null
    isCurrent: boolean
}

/** One page of results, carrying Scryfall's own total rather than the page's length. */
export interface CardPage {
    cards: Card[]
    totalCards: number
    hasMore: boolean
}

/** Mirrors FortyLife.Cards.CardPrice. Every figure is absent when TCGplayer has no number for it. */
export interface CardPrice {
    tcgPlayerId: number
    subType: string
    low: number | null
    mid: number | null
    high: number | null
    market: number | null
    directLow: number | null
}

/** Mirrors FortyLife.Api.Controllers.CardPricesResponse. */
export interface CardPrices {
    scryfallId: string
    name: string
    setCode: string
    tcgPlayerId: number | null
    prices: CardPrice[]
}

export const searchCards = (
    q: string,
    page: number,
    signal?: AbortSignal,
    order?: string,
): Promise<CardPage> =>
    request<CardPage>(
        `/cards/search?q=${encodeURIComponent(q)}&page=${page}`
        + (order === undefined ? '' : `&order=${encodeURIComponent(order)}`),
        { signal },
    )

export const getCard = (id: string, signal?: AbortSignal): Promise<Card> =>
    request<Card>(`/cards/${encodeURIComponent(id)}`, { signal })

export const getCardPrices = (id: string, signal?: AbortSignal): Promise<CardPrices> =>
    request<CardPrices>(`/cards/${encodeURIComponent(id)}/prices`, { signal })

/*
 * Collections. ⚠ `description` is Markdown source, never HTML — it is rendered to elements by
 * components/Markdown.tsx and must not reach dangerouslySetInnerHTML.
 */

export interface CollectionSummary {
    id: number
    name: string
    isPrivate: boolean
    distinctCards: number
    totalCards: number
    views: number
    createdUtc: string
    updatedUtc: string
}

export interface CollectionCardView {
    id: number
    scryfallId: string | null
    name: string
    setCode: string | null
    setName: string | null
    foil: boolean
    isCommander: boolean
    count: number
}

export interface CollectionView {
    id: number
    name: string
    description: string | null
    isPrivate: boolean
    /** Whether the caller owns it, so the page knows to offer editing. */
    mine: boolean
    ownerDisplayName: string | null
    views: number
    createdUtc: string
    updatedUtc: string
    cards: CollectionCardView[]
}

export interface CollectionInput {
    name: string
    description: string | null
    isPrivate: boolean
}

export interface CollectionCardInput {
    scryfallId: string | null
    name: string
    setCode: string | null
    setName: string | null
    foil: boolean
    isCommander: boolean
    count: number
}

/** Mirrors FortyLife.Application.CardListEntry. */
export interface CardListEntry {
    count: number
    name: string
    setCode: string | null
    foil: boolean
    isCommander: boolean
}

/** Mirrors FortyLife.Application.CardListLineError. */
export interface CardListLineError {
    line: number
    text: string
    message: string
}

export interface ResolvedCard {
    scryfallId: string
    name: string
    setCode: string
    setName: string
    foil: boolean
    isCommander: boolean
    count: number
    imageUri: string | null
}

/** @param Unresolved Parsed fine, but Scryfall knows no such card. */
export interface ImportResult {
    resolved: ResolvedCard[]
    unresolved: CardListEntry[]
    errors: CardListLineError[]
}

export const listCollections = (): Promise<CollectionSummary[]> =>
    request<CollectionSummary[]>('/collections')

export const getCollection = (id: number, signal?: AbortSignal): Promise<CollectionView> =>
    request<CollectionView>(`/collections/${id}`, { signal })

export const createCollection = (input: CollectionInput): Promise<CollectionSummary> =>
    send<CollectionSummary>('/collections', input)

export const updateCollection = (id: number, input: CollectionInput): Promise<CollectionSummary> =>
    request<CollectionSummary>(`/collections/${id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(input),
    })

export const deleteCollection = (id: number): Promise<void> =>
    request<void>(`/collections/${id}`, { method: 'DELETE' })

export const saveCollectionCards = (
    id: number,
    cards: CollectionCardInput[],
): Promise<CollectionView> =>
    request<CollectionView>(`/collections/${id}/cards`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ cards }),
    })

/** Resolves a pasted list against Scryfall without writing anything. */
export const importCardList = (rawList: string): Promise<ImportResult> =>
    send<ImportResult>('/collections/import', { rawList })

export const getCardRulings = (id: string, signal?: AbortSignal): Promise<CardRuling[]> =>
    request<CardRuling[]>(`/cards/${encodeURIComponent(id)}/rulings`, { signal })

export const getCardPrintings = (id: string, signal?: AbortSignal): Promise<CardPrinting[]> =>
    request<CardPrinting[]>(`/cards/${encodeURIComponent(id)}/printings`, { signal })

export interface DeckSummary {
    id: number
    name: string
    format: number
    isPrivate: boolean
    /** Main deck plus command zone. The maybeboard is never counted. */
    size: number
    views: number
    createdUtc: string
    updatedUtc: string
}

export interface DeckCardView {
    id: number
    /** FortyLife.Data.DeckZone — see DeckZone in components/deck.ts. */
    zone: number
    scryfallId: string | null
    name: string
    setCode: string | null
    setName: string | null
    foil: boolean
    count: number
    typeLine: string | null
    cmc: number
    colors: string | null
}

export interface DeckView {
    id: number
    name: string
    description: string | null
    format: number
    isPrivate: boolean
    /** Whether the caller owns it, so the page knows to offer editing. */
    mine: boolean
    ownerDisplayName: string | null
    views: number
    createdUtc: string
    updatedUtc: string
    cards: DeckCardView[]
}

export interface DeckInput {
    name: string
    description: string | null
    format: number
    isPrivate: boolean
}

export type DeckCardInput = Omit<DeckCardView, 'id'>

export interface DeckViolation {
    /** Empty where the violation is the deck's rather than one card's. */
    cardName: string
    reason: string
}

export interface DeckLegality {
    isLegal: boolean
    format: string
    violations: DeckViolation[]
}

/** Mirrors FortyLife.Application.FormatRules. */
export interface DeckFormatRules {
    value: number
    name: string
    minimumSize: number
    /** Set where the deck must be exactly this size rather than at least it. */
    exactSize: number | null
    copyLimit: number
    sideboardLimit: number
    hasCommander: boolean
}

export const listDecks = (): Promise<DeckSummary[]> => request<DeckSummary[]>('/decks')

export const getDeck = (id: number, signal?: AbortSignal): Promise<DeckView> =>
    request<DeckView>(`/decks/${id}`, { signal })

export const createDeck = (input: DeckInput): Promise<DeckSummary> =>
    send<DeckSummary>('/decks', input)

export const updateDeck = (id: number, input: DeckInput): Promise<DeckSummary> =>
    request<DeckSummary>(`/decks/${id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(input),
    })

export const deleteDeck = (id: number): Promise<void> =>
    request<void>(`/decks/${id}`, { method: 'DELETE' })

export const saveDeckCards = (id: number, cards: DeckCardInput[]): Promise<DeckView> =>
    request<DeckView>(`/decks/${id}/cards`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ cards }),
    })

export const getDeckLegality = (id: number, signal?: AbortSignal): Promise<DeckLegality> =>
    request<DeckLegality>(`/decks/${id}/legality`, { signal })

export const getDeckFormats = (signal?: AbortSignal): Promise<DeckFormatRules[]> =>
    request<DeckFormatRules[]>('/deck-formats', { signal })

export interface CardSet {
    code: string
    name: string
    setType: string
    cardCount: number
    releasedAt: string | null
    iconSvgUri: string | null
}

export const listSets = (signal?: AbortSignal): Promise<CardSet[]> =>
    request<CardSet[]>('/sets', { signal })

export const getSet = (code: string, signal?: AbortSignal): Promise<CardSet> =>
    request<CardSet>(`/sets/${encodeURIComponent(code)}`, { signal })

export interface AccountDeck {
    id: number
    name: string
    format: number
    isPrivate: boolean
    size: number
    updatedUtc: string
}

export interface AccountCollection {
    id: number
    name: string
    isPrivate: boolean
    totalCards: number
    updatedUtc: string
}

export interface Account {
    id: number
    email: string
    displayName: string
    /** Markdown source. Rendered by the client, never stored as HTML. */
    aboutMe: string | null
    createdUtc: string
    emailConfirmed: boolean
    deckCount: number
    collectionCount: number
    recentDecks: AccountDeck[]
    recentCollections: AccountCollection[]
}

export interface AccountInput {
    displayName: string
    aboutMe: string | null
}

export const getAccount = (signal?: AbortSignal): Promise<Account> =>
    request<Account>('/account', { signal })

export const updateAccount = (input: AccountInput): Promise<Account> =>
    request<Account>('/account', {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(input),
    })
