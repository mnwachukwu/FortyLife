/** The banner that replaces the old `TempData["AlertMsg"]` string of Bootstrap markup. */
export type Severity = 'success' | 'error' | 'warning' | 'info'

export interface Notice {
    severity: Severity
    message: string
}

export function Alert({ notice }: { notice: Notice | null }) {
    if (notice === null) {
        return null
    }

    return (
        // role="alert" so a screen reader announces it: the banner appears after an action rather
        // than being present when the page loads.
        <p className="alert" data-severity={notice.severity} role="alert">
            {notice.message}
        </p>
    )
}
