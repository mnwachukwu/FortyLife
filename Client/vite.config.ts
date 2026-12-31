import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
    plugins: [react()],

    resolve: {
        // ⚠ Both @pluperfect packages are file: dependencies, which npm installs as symlinks, and the
        // hCaptcha checkout carries its own React. Without this, React resolved through that symlink
        // is a different copy from the application's, and two Reacts in one page make every hook
        // throw — the register page crashed to a blank screen with "Cannot read properties of null
        // (reading 'useRef')". Nothing at build time catches it.
        dedupe: ['react', 'react-dom'],
    },

    optimizeDeps: {
        // Vite pre-bundles dependencies and caches the result. A linked package that changes on disk
        // keeps serving the cached copy, so an edit in the sibling appears to do nothing here.
        exclude: ['@pluperfect/hcaptcha', '@pluperfect/jwt'],
    },

    server: {
        // ⚠ strictPort: without it Vite moves to the next free port and the API refuses the new
        // origin, which surfaces as every request failing CORS rather than as a port conflict.
        port: 6210,
        strictPort: true,
    },
})
