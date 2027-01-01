# Security Architecture & Hardening

This document summarizes the security controls implemented in Cabrynt and the remaining items to address before re-deploying the application for public traffic.

## Implemented Controls

- **CSRF & origin protection**: Cookie-authenticated and authentication endpoints (`POST`/`PATCH`/`DELETE` under `/api/public/auth`, `/api/public/rides`, `/api/public/tickets`, and `/api/private`) require an ASP.NET Core Antiforgery handshake:
  1. Call `GET /api/public/auth/csrf` with credentials enabled (`Cache-Control: no-store`).
  2. Retain the `Cabrynt.Csrf` cookie and send the returned token in the `X-CSRF-TOKEN` header.
  3. Re-fetch the token after login, logout, or any identity change. Never place tokens in URLs or logs.
  When an `Origin` header is present on a protected write, the API also checks it against the same origin and configured `Cors:AllowedOrigins`.
- **Authentication throttling**: The `AuthRateLimits` section (environment prefix `AuthRateLimits__`) configures process-local fixed-window limits with defaults: `LoginAttemptsPerAccount=10`, `AccountWindowMinutes=15`, `MaxTrackedAccounts=10000`, `LoginRequestsPerMinute=30`, `RegistrationRequestsPerMinute=5`, and `GlobalRequestsPerMinute=100`. All values must be positive; limits fail closed at capacity and return `429 Too Many Requests`. Account keys are normalized and SHA-256 hashed in memory (no raw emails stored or logged).
- **Auth & validation hygiene**: Emails are trimmed and lowercased consistently, missing-user logins perform a dummy password verification to reduce timing differences, `PasswordVerificationResult.SuccessRehashNeeded` triggers an immediate rehash, and raw database exceptions are never returned to clients.
- **Browser & API headers**: Both the Next.js frontend (`next.config.mjs`) and the ASP.NET Core API emit framing, MIME-sniffing, and referrer-policy headers (`X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, plus `Content-Security-Policy: frame-ancestors 'none'` on the frontend and `HSTS` outside Development on the API). Swagger UI is enabled only in `Development`.
- **Model artifact integrity**: Startup downloads from GitHub Releases are size-bounded, fall back cleanly to cache/OSRM on timeouts or errors, validate the full 23-feature contract and SHA-256 from companion metadata, and verify against the pinned `TripDurationModel:ExpectedSha256` value when configured.
- **Supply chain & CI/CD**: GitHub Actions workflows are pinned to commit SHAs with minimal `permissions`, image publication is gated on backend and frontend CI checks (including `npm audit --omit=dev` and failing NuGet vulnerability audits), and `Deploy Production` validates immutable `sha256:<64 hex>` image digests before Azure login. Dependabot monitors NuGet, npm, pip, Docker, and GitHub Actions.
- **Containers & local defaults**: Backend, frontend (with production-only `node_modules`), and OSRM containers run as non-root users. Local Compose binds PostgreSQL and pgAdmin ports to `127.0.0.1`. In Bicep, the OSRM Container App has no Azure managed identity and mounts its graph share `ReadOnly`; backend and OSRM define liveness/readiness probes.

## Before Re-Deploying to Production

The cloud deployment is currently stopped. If re-deploying for real users, address these items first:

1. **PostgreSQL TLS & least privilege**: Change `SSL Mode=Require` to `SSL Mode=VerifyFull` in `infra/modules/applications.bicep` (Npgsql 8+ does not verify server certificates under `Require`), and use a dedicated non-admin runtime database role separate from the migration job.
2. **Session revocation & cookie topology**: Add server-side session or security-stamp validation (`ValidatePrincipal`) with an absolute lifetime, and consider serving frontend and API under the same site (or via proxy) to avoid third-party cookie blocking of `SameSite=None`.
3. **Quotas, pagination & MFA**: Add pagination to `/api/public/rides`, `/api/public/tickets`, and `/api/private/tickets`; add per-user rate limits on authenticated writes; and use a shared store for auth rate limits when scaling beyond a single replica.
4. **GitHub environment settings**: Ensure branch protection rules, required deployment-environment reviewers, Azure OIDC subject restrictions, and Dependabot alerts are enabled in repository/cloud settings.
