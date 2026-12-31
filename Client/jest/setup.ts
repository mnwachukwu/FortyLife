import '@testing-library/jest-dom'

// api.ts reads these at import time. The site key is hCaptcha's published test key.
process.env.VITE_API_URL ??= 'https://localhost:6211'
process.env.VITE_HCAPTCHA_SITE_KEY ??= '10000000-ffff-ffff-ffff-000000000001'
