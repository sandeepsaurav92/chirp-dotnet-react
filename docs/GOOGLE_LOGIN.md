# Google login and email setup

Chirp supports three ways to sign in:

1. **Demo account** — `demo@xclone.io` / `demo1234` (always available, no setup).
2. **Email sign-up** — `POST /api/auth/register`, passwords stored as PBKDF2 hashes.
3. **Google sign-in** — the frontend gets a Google ID token and sends it to
   `POST /api/auth/google`, where the API verifies it server-side.

Google login and email are optional. Without the configuration below, Google
login returns `501 { "message": "Google login is not configured on the server..." }`
and emails are skipped with a log line. Everything else keeps working.

## 1. Create a Google OAuth client ID

1. Go to the [Google Cloud Console](https://console.cloud.google.com/) and
   create a new project (for example `chirp-x-clone`), or select an existing one.
2. Open **APIs & Services -> OAuth consent screen**.
   - User type: **External**.
   - App name: `Chirp`, support email: your email, developer contact: your email.
   - Save. You do not need to add scopes beyond the defaults (email/profile).
   - While the app is in "Testing" mode, add your own Google account under
     **Test users**, or click **Publish app** so anyone can sign in.
3. Open **APIs & Services -> Credentials -> Create Credentials -> OAuth client ID**.
   - Application type: **Web application**.
   - Name: `Chirp Web`.
   - **Authorized JavaScript origins** — add both:
     - `https://sandeepsaurav92.github.io`
     - `http://localhost:5173`
   - No redirect URI is needed for the Google Identity Services ID-token flow.
4. Click **Create** and copy the **Client ID**
   (it looks like `1234567890-abc123.apps.googleusercontent.com`).
   The client secret is **not** used by this app — do not commit it anywhere.

## 2. Configure the backend (Render)

In your Render web service for the API, add an environment variable:

| Variable | Value |
| --- | --- |
| `GOOGLE_CLIENT_ID` | the Client ID from step 1 |
| `JWT_KEY` | a long random secret (signs Chirp's own JWTs) |

The API verifies each Google ID token against
`https://oauth2.googleapis.com/tokeninfo`, checking that the audience (`aud`)
equals `GOOGLE_CLIENT_ID`, the issuer is `accounts.google.com`, and the token
has not expired. On first sign-in an account is created automatically with a
handle derived from the email prefix, and the Google profile picture is stored
as `avatarUrl`.

## 3. Configure the frontend (GitHub Pages)

In the GitHub repository, go to **Settings -> Secrets and variables -> Actions ->
Variables** and add:

| Variable | Value |
| --- | --- |
| `VITE_GOOGLE_CLIENT_ID` | the same Client ID from step 1 |
| `VITE_API_URL` | the deployed API base URL (for example `https://chirp-api.onrender.com`) |

The Pages workflow passes both to the Vite build. Redeploy (push to `main` or
run the workflow manually) after changing them. For local development, put
`VITE_GOOGLE_CLIENT_ID=...` and `VITE_API_URL=http://localhost:10000` in
`frontend/.env.local`.

## 4. Welcome and password-reset email (SMTP)

Sign-up sends a welcome email and "forgot password" sends a reset link. Both
use SMTP through `System.Net.Mail.SmtpClient`, configured by environment
variables on the API host:

| Variable | Example | Notes |
| --- | --- | --- |
| `SMTP_HOST` | `smtp.gmail.com` | |
| `SMTP_PORT` | `587` | default `587` |
| `SMTP_USER` | `you@gmail.com` | |
| `SMTP_PASS` | *(app password)* | see below, never your real Gmail password |
| `SMTP_FROM` | `you@gmail.com` | optional, defaults to `SMTP_USER` |
| `SMTP_ENABLE_SSL` | `true` | optional, default `true` |
| `APP_URL` | `https://sandeepsaurav92.github.io/x-clone-dotnet-react/` | used for links in emails |

If these are not set, the API logs
`SMTP not configured; welcome email skipped for {email}` (or the password-reset
equivalent) and continues normally — sign-up never fails because of email.

### Using Gmail as the SMTP server

Gmail does not accept your normal account password from apps. You need an
**App Password**, which requires 2-Step Verification:

1. Turn on **2-Step Verification** for your Google account
   (Google Account -> Security -> 2-Step Verification).
2. Go to [App passwords](https://myaccount.google.com/apppasswords), create one
   named `Chirp`, and copy the 16-character password.
3. Set `SMTP_HOST=smtp.gmail.com`, `SMTP_PORT=587`, `SMTP_USER=you@gmail.com`,
   and `SMTP_PASS` to that app password on the API host (for example Render
   environment variables). Never commit it to the repository.

Password reset links look like
`{APP_URL}/?resetToken=...&email=...`, expire after 1 hour, and can be used
only once. The token is stored only as a SHA-256 hash and is never returned in
an API response. Your password is never included in any email.
