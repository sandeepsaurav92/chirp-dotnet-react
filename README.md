# Chirp

A social app built as a portfolio project: an **ASP.NET Core 8 Web API**
backend with JWT authentication and a **React + Vite** frontend.

- **Live frontend:** https://sandeepsaurav92.github.io/chirp-dotnet-react/
- **Demo login:** `demo@chirp.io` / `demo1234`
- You can also sign up with email, or sign in with Google when configured
  (see [docs/GOOGLE_LOGIN.md](docs/GOOGLE_LOGIN.md)).

## Screenshots

![Timeline](docs/screenshots/timeline.png)
![Login](docs/screenshots/login.png)
![Profile](docs/screenshots/profile.png)

## Features

- Timeline with seeded posts, likes, reposts, and reply threads (280-character limit)
- Communities: discover/search, create with purpose and rules, join/leave,
  admin and moderator roles, community timelines, audience selector on the
  composer (Everyone or a joined community), joined communities pinned in the nav
- Pages: brand/creator profiles with their own handle, category, followers and
  timeline; owners and admins post as the page
- User profiles, follow/unfollow, who-to-follow suggestions
- Search across users and posts, trending hashtags, notifications
- JWT auth: demo login, email sign-up (PBKDF2-hashed passwords), Google sign-in
- Welcome email on sign-up and forgot/reset password via SMTP (optional)
- Swagger UI for exploring the API
- Unit tests (xUnit), Docker support, GitHub Actions CI, GitHub Pages deployment

## Architecture

```mermaid
flowchart LR
  UI[React + TypeScript SPA<br/>GitHub Pages] -->|REST + JWT| API[ASP.NET Core 8 API<br/>Render / Docker]
  API --> CORE[Chirp.Core<br/>services + interfaces]
  CORE --> STORE[(In-memory store<br/>seeded demo data)]
  API --> GOOGLE[Google tokeninfo<br/>ID token verification]
  API --> SMTP[SMTP<br/>welcome + reset email]
```


```
src/
  Chirp.Core/    Domain models, DTOs, store interface + in-memory store,
                 services (auth, posts, users, discovery), password hashing
  Chirp.Api/     ASP.NET Core controllers, JWT issuing/verification,
                 Google token verification, SMTP email service
tests/
  Chirp.Tests/   xUnit tests for validation, toggles, ordering, search,
                 registration, handle derivation, and reset tokens
frontend/        React + Vite single-page app
```

The API uses an **in-memory store behind interfaces** (`IChirpStore`), seeded
with demo users and posts. Data resets when the process restarts, which keeps
the demo free to host; swapping in a database means implementing one interface.

## API

All endpoints except `/health`, `/api/auth/login`, `/api/auth/register`,
`/api/auth/google`, `/api/auth/forgot`, and `/api/auth/reset` require a
`Authorization: Bearer <token>` header. Errors are JSON: `{ "message": "..." }`.

| Method | Route | Description |
| --- | --- | --- |
| GET | `/health` | Health check: `{ status, version }` |
| POST | `/api/auth/login` | Log in with `{ email, password }` -> `{ token, user }` |
| POST | `/api/auth/register` | Sign up with `{ name, handle, email, password }` -> `{ token, user }` |
| POST | `/api/auth/google` | Sign in with a Google ID token `{ idToken }` -> `{ token, user }` |
| POST | `/api/auth/forgot` | Request a password-reset email (always returns 200) |
| POST | `/api/auth/reset` | Reset password with `{ email, token, newPassword }` |
| GET | `/api/timeline` | All posts, newest first |
| POST | `/api/posts` | Create a post `{ text }` (max 280 chars) |
| POST | `/api/posts/{id}/like` | Toggle like |
| POST | `/api/posts/{id}/repost` | Toggle repost |
| GET | `/api/posts/{id}/replies` | Replies to a post |
| POST | `/api/posts/{id}/reply` | Reply to a post |
| GET | `/api/users/{handle}` | Profile + posts |
| POST | `/api/users/{handle}/follow` | Toggle follow |
| GET | `/api/search?q=` | Search users and posts |
| GET | `/api/trends` | Trending hashtags |
| GET | `/api/suggestions` | Who to follow |
| GET | `/api/notifications` | Notifications |
| GET | `/api/communities?q=` | Discover/search communities (joined first) |
| POST | `/api/communities` | Create community `{ name, purpose, category, rules }` (creator = admin) |
| GET | `/api/communities/{id}` | Community detail + timeline |
| POST | `/api/communities/{id}/join` / `/leave` | Join or leave a community |
| GET | `/api/communities/{id}/posts` | Community timeline |
| POST | `/api/communities/{id}/posts` | Post into a community (members only) |
| POST | `/api/communities/{id}/moderators` | Promote a member to moderator (admin only) |
| GET | `/api/pages?q=` | Discover/search brand/creator pages |
| POST | `/api/pages` | Create page `{ name, handle, category, bio }` (creator = owner) |
| GET | `/api/pages/{handle}` | Page profile + timeline |
| POST | `/api/pages/{handle}/follow` | Toggle following a page |
| GET | `/api/pages/{handle}/posts` | Page timeline |
| POST | `/api/pages/{handle}/posts` | Post as the page (owner/admins only) |

Swagger UI is available at `/swagger` on the API host.

## Run locally

Backend (requires the .NET 8 SDK):

```bash
dotnet run --project src/Chirp.Api
# API on http://localhost:5000 by default, Swagger at /swagger
```

Or with Docker:

```bash
docker compose up --build
# API on http://localhost:10000, health check at /health
```

Frontend:

```bash
cd frontend
npm install
npm run dev
# http://localhost:5173
```

Run the tests:

```bash
dotnet test tests/Chirp.Tests/Chirp.Tests.csproj
```

## Configuration

Backend environment variables:

| Variable | Required | Description |
| --- | --- | --- |
| `ASPNETCORE_HTTP_PORTS` | No | Port to listen on (Docker default `10000`) |
| `JWT_KEY` | Production | Secret used to sign JWTs (dev fallback included) |
| `GOOGLE_CLIENT_ID` | No | Enables Google sign-in; see [docs/GOOGLE_LOGIN.md](docs/GOOGLE_LOGIN.md) |
| `SMTP_HOST` / `SMTP_PORT` / `SMTP_USER` / `SMTP_PASS` / `SMTP_FROM` / `SMTP_ENABLE_SSL` | No | Enables welcome and password-reset email |
| `APP_URL` | No | Frontend URL used in email links |

Frontend build variables (GitHub Actions repository variables for Pages):

| Variable | Description |
| --- | --- |
| `VITE_API_URL` | Deployed API base URL |
| `VITE_GOOGLE_CLIENT_ID` | Google OAuth client ID for the sign-in button |
| `VITE_BASE` | Set by the Pages workflow to `/chirp-dotnet-react/` |

## Database

The live demo runs on an **in-memory store** (`InMemoryChirpStore`) behind the
`IChirpStore` interface, so hosting stays free and data resets on restart.
The production-shaped relational design for the same model lives in
[`database/`](database/):

- [`database/schema.sql`](database/schema.sql) — SQL Server (T-SQL) DDL:
  primary/foreign keys, unique constraints and indexes for every table.
- [`database/seed.sql`](database/seed.sql) — the same demo data the app seeds
  in memory (9 users, 18 timeline posts, 4 communities, 4 pages, trends,
  notifications). Password hashes are a placeholder on purpose: a real PBKDF2
  hash is generated by the app at startup and is never committed.

| Table | Holds |
| --- | --- |
| `Users` | Accounts; unique `Handle` and `Email`, PBKDF2 `PasswordHash` |
| `Posts` | Posts and replies (`ReplyToId` self-FK); `CommunityId` / `PageId` pick the audience timeline |
| `PostLikes`, `PostReposts` | One row per user per post — the toggle tables behind `likedByMe` / `repostedByMe` |
| `Follows` | Follower -> followee pairs (self-follow blocked by a CHECK) |
| `Communities`, `CommunityMembers` | Topic spaces; membership with `Admin` / `Moderator` / `Member` role |
| `Pages`, `PageAdmins`, `PageFollowers` | Brand/creator pages, who may post as the page, who follows it |
| `Notifications` | Recipient (`UserId`), actor and text |
| `Trends` | Trending hashtags with post counts |
| `PasswordResetTokens` | Hashed, single-use reset tokens with expiry |

How the entities relate (ER sketch):

```mermaid
erDiagram
  Users ||--o{ Posts : authors
  Posts ||--o{ Posts : "replies to"
  Users ||--o{ PostLikes : likes
  Posts ||--o{ PostLikes : "liked by"
  Users ||--o{ PostReposts : reposts
  Posts ||--o{ PostReposts : "reposted by"
  Users ||--o{ Follows : follows
  Users ||--o{ CommunityMembers : joins
  Communities ||--o{ CommunityMembers : has
  Communities ||--o{ Posts : "community timeline"
  Users ||--o{ Pages : owns
  Pages ||--o{ PageAdmins : "posted by"
  Pages ||--o{ PageFollowers : "followed by"
  Pages ||--o{ Posts : "page timeline"
  Users ||--o{ Notifications : receives
  Users ||--o{ PasswordResetTokens : resets
```

Counts the UI shows (`Posts.Likes`, `Users.Followers`, ...) are stored columns
kept in sync with the toggle tables in the same transaction, mirroring how the
in-memory entities carry counts next to their `LikedBy` / `RepostedBy` sets.

### Swapping in EF Core

Nothing above the store changes. The steps would be:

1. Add `Microsoft.EntityFrameworkCore.SqlServer` and a `ChirpDbContext` with a
   `DbSet` per table; map the existing entities (`UserEntity`, `PostEntity`,
   ...) with fluent configuration, or generate the model from `schema.sql`.
2. Write `EfChirpStore : IChirpStore` — `FindUserByHandle` becomes a LINQ query
   on `Users`, `AddPost` an `INSERT`, `SetFollowing` an insert/delete on
   `Follows`, and so on. The `SyncRoot` lock goes away; the database provides
   the concurrency control.
3. Register it in `Program.cs` (`AddDbContext` + `AddScoped<IChirpStore,
   EfChirpStore>`) with a connection string from configuration, and run
   `schema.sql` + `seed.sql` (or EF migrations) once.

Services, controllers, DTOs and the frontend stay exactly as they are — that is
the point of putting storage behind one interface.

## Deployment

- **Frontend:** GitHub Pages via `.github/workflows/pages.yml` on every push to
  `main` (with an SPA `404.html` fallback).
- **Backend:** any Docker host. The included `Dockerfile` is a multi-stage
  build that listens on `ASPNETCORE_HTTP_PORTS` (default `10000`), which suits
  free tiers such as Render. Set `JWT_KEY`, and optionally `GOOGLE_CLIENT_ID`
  and the `SMTP_*` variables, then point the `VITE_API_URL` repository variable
  at the deployed API.
- **CI:** `.github/workflows/ci.yml` builds and tests the backend and builds
  the frontend on pushes and pull requests.

## Notes

- Passwords are hashed with PBKDF2 (HMAC-SHA256, random salt) and are never
  emailed. Password-reset tokens are hashed at rest, expire after 1 hour, and
  are single-use.
- This is a demo/portfolio project: the in-memory store means accounts and
  posts do not persist across API restarts.
