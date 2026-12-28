# Chirp frontend

React + TypeScript + Vite frontend for Chirp, an X-style clone built as a
learning/portfolio project (not affiliated with X).

## Run locally

```bash
npm install
npm run dev
```

The API base URL comes from `VITE_API_URL` (empty means same origin, which is
what you want behind a dev proxy). For a separately hosted backend:

```bash
VITE_API_URL=https://your-api.example.com npm run dev
```

`VITE_BASE` sets the Vite `base` for sub-path hosting such as GitHub Pages
project sites.

## Build

```bash
npm run build
```

Demo login (prefilled on the sign-in screen): `demo@xclone.io` / `demo1234`.
The JWT is stored in `localStorage` under `chirp_token`. There is no offline
demo fallback: if the API is unreachable the UI shows an error banner (the
free-tier backend can take about a minute to wake up).

## Google login (optional)

"Continue with Google" uses Google Identity Services. To enable it:

1. In Google Cloud Console, create an OAuth 2.0 Client ID of type
   "Web application".
2. Add your origins under "Authorized JavaScript origins"
   (for example `http://localhost:5173` and your deployed site origin).
3. Set `VITE_GOOGLE_CLIENT_ID` to that client ID when building/running the
   frontend, and configure the backend with the same client ID so it can
   verify the ID token sent to `POST /api/auth/google`.

Without `VITE_GOOGLE_CLIENT_ID` the login page shows a setup note instead of
a Google button; the demo login and sign-up still work.

## Accounts

Sign up (`POST /api/auth/register`), forgot password
(`POST /api/auth/forgot`) and reset password (`POST /api/auth/reset`, via a
`?resetToken=...&email=...` link) are built into the login page.
