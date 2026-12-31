/**
 * The Black Lotus bloom from the old site's `_LotusModal.cshtml` and `legacy/BlackLotus.css`.
 *
 * ⚠ Inline rather than a modal. The original was a full-screen `data-backdrop="static"` dialog
 * opened on every search submit and card click, because each of those was a server round trip with
 * a blank page at the end of it. Client-side routing has no such gap, so this marks the region that
 * is actually waiting instead of blocking the whole page.
 */

/** Petals per layer, and the Z rotation step that spaces them. Layer 1 is the outermost. */
const LAYERS = [
    { petals: 8, step: 45, tiltX: 15, petalWidth: 72, svgTiltX: 75, offset: 18, bloom: 1000, delay: 0 },
    { petals: 6, step: 60, tiltX: 30, petalWidth: 60, svgTiltX: 60, offset: 15, bloom: 1100, delay: 150 },
    { petals: 3, step: 120, tiltX: 60, petalWidth: 48, svgTiltX: 30, offset: 12, bloom: 1200, delay: 300 },
]

/** One petal, the same path the original repeated seventeen times. */
const PETAL =
    'M0,100 C0,66.6666667 12,33.3333333 36,0 C60,33.3333333 72,66.6666667 72,100 '
    + 'C72,133.333333 60,166.666667 36,200 C12,166.666667 0,133.333333 0,100 Z'

export function Lotus({ label = 'Loading' }: { label?: string }) {
    return (
        <div className="lotus-container" role="status" aria-label={label}>
            {LAYERS.map((layer) => (
                <div className="lotus" key={layer.petals}>
                    <ul>
                        {Array.from({ length: layer.petals }, (_, index) => {
                            // The original wrote one nth-child rule per petal — seventeen of them.
                            // The angle is just (index + 1) * step, so it is computed here instead.
                            const angle = (index + 1) * layer.step

                            return (
                                <li
                                    // Fixed-length list, never reordered.
                                    key={angle}
                                    style={{
                                        top: `${layer.offset}px`,
                                        left: `calc(50% - ${layer.offset}px)`,
                                        transform: `rotateZ(${angle}deg) rotateX(${layer.tiltX}deg) rotateY(5deg)`,
                                    }}
                                >
                                    <svg
                                        viewBox="0 0 72 200"
                                        style={{
                                            width: `${layer.petalWidth}px`,
                                            transform: `rotateX(${layer.svgTiltX}deg)`,
                                            animationDuration: `${layer.bloom}ms`,
                                            animationDelay: `${layer.delay}ms`,
                                        }}
                                    >
                                        <path d={PETAL} />
                                    </svg>
                                </li>
                            )
                        })}
                    </ul>
                </div>
            ))}

            {/* The petals' fill. A gradient needs a real SVG element to live in, and this one is
                sized to nothing so it takes no space. */}
            <svg className="lotus-gradient" aria-hidden="true">
                <defs>
                    <radialGradient cx="50%" cy="5%" fx="50%" fy="5%" id="lotus-gradient" r="110%">
                        <stop offset="0%" stopColor="#1c0f3d" />
                        <stop offset="100%" stopColor="#000" />
                    </radialGradient>
                </defs>
            </svg>
        </div>
    )
}
