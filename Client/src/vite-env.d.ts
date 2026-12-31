/// <reference types="vite/client" />

interface ImportMetaEnv {
    /** The API's own origin. A separate origin from the client in every environment, on purpose. */
    readonly VITE_API_URL: string

    /** hCaptcha's public site key. Absent until one is issued for forty.life. */
    readonly VITE_HCAPTCHA_SITE_KEY?: string
}

interface ImportMeta {
    readonly env: ImportMetaEnv
}
