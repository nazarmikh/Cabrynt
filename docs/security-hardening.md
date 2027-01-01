# Local security hardening

The security/local-hardening branch contains separate commits for dependencies, CI, authentication budgets, CSRF and browser headers. Review/cherry-pick them in order; later commits depend on earlier ones. Nothing has been pushed or deployed by the implementation task.

## Request protection and rollout

Deploy frontend and backend changes together in a controlled release. The old frontend does not send CSRF tokens; after the backend update it will reject old-client writes. Refresh open clients after rollout. Existing auth cookies remain valid; session revocation is separate work.

Before any auth, ride, ticket or private API write:
1. GET /api/public/auth/csrf with credentials/cookies enabled.
2. Keep its Cabrynt.Csrf cookie and send the JSON token as X-CSRF-TOKEN on the write, alongside the authentication cookie when signed in.
3. Obtain a fresh token after login/logout or another identity change. Never place tokens in URLs or logs.

The token endpoint returns no-store responses. CORS still restricts browser access to configured frontend origins. Public model-estimate requests remain anonymous and rate-limited; they do not mutate account state. Manual HTTP tools and Swagger users must also perform the handshake. Third-party cookie blocking can still prevent separate-site login; this change does not alter hosting topology.

## Configurable auth budgets

Use the AuthRateLimits configuration section (environment prefix AuthRateLimits__). Defaults are defined in AuthRateLimitOptions: LoginAttemptsPerAccount=10, AccountWindowMinutes=15, MaxTrackedAccounts=10000, LoginRequestsPerMinute=30, RegistrationRequestsPerMinute=5, GlobalRequestsPerMinute=100. Values must be positive.

Account budgets count every valid login attempt, including successful ones, and do not reset on success. This bounds concurrent verification work. The global budget includes all /api/public/auth requests, including the CSRF handshake. Limits return HTTP 429. Account keys are normalized and hashed in bounded memory; no email values are stored there. This is a single-process control: restart clears budgets, and scaling requires shared enforcement. Verify Azure ingress strips/normalizes forwarded client headers before relying on client-IP budgets. Admin MFA, session revocation and verified-email registration remain follow-up work.

## Releases

Image publication waits for backend/frontend reusable checks. Deploy Production accepts backend_image_digest and osrm_image_digest in sha256:<64 lowercase hex> form, using image@digest references. Copy digests from the validated published build. The workflow validates inputs before Azure login and pinned action commits replace mutable tags.

The scoped minimatch override patches the lint parser's development dependency while its upstream range still selects an affected major. Revisit the override when typescript-eslint updates its supported range. Full npm audit and lint must continue to pass.

## Verification and outstanding work

Validated locally with isolated PostgreSQL: unit/integration tests, frontend token/header tests, frontend lint/types/production build, normal .NET formatting and current package advisory checks, plus actionlint. The test database contains only disposable test data.

Cloud identity separation, restricted database roles and VerifyFull TLS, revocable sessions, quotas/pagination, admin recovery/MFA, and container/model hardening remain open in security-audit.md. A local passing build does not establish the state of the deployed application.
