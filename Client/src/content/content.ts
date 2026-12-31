/** One line of copy. */
export interface Entry {
    text: string

    /**
     * Why this is not shipped. Naming the reason is the point — an unexplained flag gets cleared by
     * whoever next reads the file.
     */
    pending?: string
}
