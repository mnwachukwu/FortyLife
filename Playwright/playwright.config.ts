// Integration tests: each spec uses one feature the way a person does, through the built client, the
// real API, and a SQLite file. Only the outside services are fakes — Scryfall, mail, and the captcha.
// Both servers below start fresh for every run and stop with it.

import { defineConfig, devices } from '@playwright/test'

const API = 'http://localhost:6215'
const CLIENT = 'http://localhost:6214'

export default defineConfig({
    testDir: './tests',

    // Every spec shares the one database the host starts with.
    workers: 1,
    fullyParallel: false,

    // ⚠ Generous on purpose. Registering and signing in each cost an Argon2 hash against a cold
    // server, which outruns the 5s default: the button sits on "Signing in…" and the assertion gives
    // up while the request is still in flight.
    timeout: 90_000,
    expect: { timeout: 20_000 },

    forbidOnly: !!process.env.CI,
    reporter: [['list'], ['html', { open: 'never' }]],

    use: {
        baseURL: CLIENT,
        trace: 'retain-on-failure',
        screenshot: 'only-on-failure',
    },

    projects: [
        {
            name: 'desktop',
            testIgnore: /phone\.spec\.ts/,
            // channel: 'chrome' drives the installed browser, so a run needs no downloaded bundle.
            use: { ...devices['Desktop Chrome'], channel: 'chrome', viewport: { width: 1280, height: 900 } },
        },
        {
            name: 'phone',
            testMatch: /phone\.spec\.ts/,
            // 360px is the narrow end of what real phones report, and where the nav has to have collapsed.
            use: { ...devices['Pixel 5'], channel: 'chrome', viewport: { width: 360, height: 800 } },
        },
    ],

    webServer: [
        {
            command: 'dotnet run --project FortyLife.E2E.Host -c Debug --no-launch-profile',
            cwd: '../Server',
            url: `${API}/health`,
            reuseExistingServer: false,
            timeout: 180_000,
            stdout: 'pipe',
            stderr: 'pipe',
        },
        {
            // ⚠ The built client behind vite preview, never the dev server: a production bundle is
            // what ships, and it is the only one that exercises the real asset paths.
            command:
                'npx vite build --outDir ../Playwright/.client --emptyOutDir && '
                + 'npx vite preview --outDir ../Playwright/.client --port 6214 --strictPort',
            cwd: '../Client',
            env: {
                VITE_API_URL: API,
                // hCaptcha's own public test key, which the host's bypass accepts.
                VITE_HCAPTCHA_SITE_KEY: '10000000-ffff-ffff-ffff-000000000001',
            },
            url: CLIENT,
            reuseExistingServer: false,
            timeout: 180_000,
        },
    ],
})
