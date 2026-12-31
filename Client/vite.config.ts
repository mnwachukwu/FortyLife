import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
    plugins: [react()],
    server: {
        // ⚠ strictPort: without it Vite moves to the next free port and the API refuses the new
        // origin, which surfaces as every request failing CORS rather than as a port conflict.
        port: 6210,
        strictPort: true,
    },
})
