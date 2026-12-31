import '@fontsource/lato/400.css'
import '@fontsource/lato/700.css'
// The two icon fonts that ship a woff2. Their class rules carry the glyph mappings; the
// @font-face in each was repointed at /fonts/*.woff2, the only path that resolves from here.
import './styles/vendor/mana.min.css'
import './styles/vendor/keyrune.min.css'
import './index.css'

import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { App } from './App.tsx'
import { SessionProvider } from './session.tsx'

const root = document.getElementById('root')

if (root === null) {
    throw new Error('index.html has no #root.')
}

createRoot(root).render(
    <StrictMode>
        <BrowserRouter>
            <SessionProvider>
                <App />
            </SessionProvider>
        </BrowserRouter>
    </StrictMode>,
)
