# Cabrynt security audit

Updated: 2026-11-10. Status: selected remediation implemented and committed locally on security/local-hardening; deployment verification and remaining findings pending. This is not a guarantee of security or evidence that a compromise occurred.

## Resume summary
- Repository: C:\Users\Hecos\Documents\Projects\Cabrynt; GitHub: https://github.com/nazarmikh/Cabrynt.
- Reviewed HEAD: 61055ed41a0270578278f963aca0a08a7f88c62c. Local origin/main and latest commit returned by GitHub connector matched. Tracked worktree was clean before the audit; only this report is intentionally added.
- Current authorization: implement agreed items #1/#2/#3/#5/#9 and commit locally. No pushes, issues, deployments, destructive production tests or production database access. Original audit observations below describe the pre-remediation revision.
- Priority: dependencies (F01), login protection (F02), workload identity separation (F03), database least privilege/TLS (F04/F06), session revocation (F05).
- On continuation: compare current revision and working changes, read the relevant finding, then verify/fix only within newly authorized scope. Keep findings concise; never copy secret values.

## Implementation checkpoint
Branch: security/local-hardening, based on 61055ed4. No history rewritten and no remote changes.
- dc164670: patched dependency graph (F01); zero npm advisories including dev, zero NuGet advisories for all three projects. Next/eslint-config-next 16.4.6; .NET 10.0.15 central transitive pin for DataProtection. Removed unused direct Zod; scoped minimatch override for the lint parser, pending an upstream dependency-range update.
- 60a76b24: CI input/action/publication hardening. Immutable digest deploy inputs; reusable backend/frontend quality jobs gate publication. Environment/branch/OIDC configuration remains external.
- 0290cc79: application login/registration budgets (F02 mitigation). Defaults: 10 login attempts/account/15min, 30 login requests/client/min, 5 registrations/client/min, 100 auth-path requests/global/min. Account map is bounded at 10,000 entries and fails closed at capacity. Tracking is per process and clears on restart; a shared store is required before multi-replica scaling. Proxy sanitation, MFA and external abuse protection remain unverified/outstanding.
- 746eb575: CSRF token handshake on auth/ride/ticket/private writes, including anonymous login/register and logout (F09 local fix). Frontend shares the initial token request and discards tokens after login/logout identity changes. See docs/security-hardening.md for manual clients and coordinated rollout.
- 1f9e4be7: global frontend frame-ancestors none / DENY, nosniff, referrer policy (F08 local fix). Live responses still reflect the old deployment until published.
Verification: 47 unit and 49 integration tests pass on isolated PostgreSQL; 3 frontend security tests pass; lint/typecheck/build, dotnet format verification and actionlint pass. A final rerun is recorded below if results change. No security warnings suppressed to obtain test success.
Remaining: F03/F04/F05/F06/F07/F10; cloud trust/RBAC/privilege/TLS verification; session revocation; quotas; admin recovery/MFA; container/model-supply-chain hardening. Do not mark F02 fully closed until deployed controls and client-IP behavior are verified.

## Original audit findings
Severity describes likely impact under the stated prerequisites. Source-confirmed configuration defects are distinguished from verified live behavior. No remote exploit was attempted or demonstrated.

### F01 — High remediation priority: vulnerable dependency versions
Evidence: src/frontend/package.json:51 and package-lock.json:7504,8409,8568,9392. A fresh production npm audit reports four affected packages: next 16.3.5 (critical advisory category), sharp 0.35.4 (high), source-map-js 1.2.1 (high), zod 3.25.76 (high). These are package counts, not four demonstrated application exploits.

Exposure qualification: next.config.mjs:6-8 disables image optimization; searches found no ImageResponse/next/og, Server Actions, use-cache functions or Draft Mode usage. No application imports of Zod were found. Therefore do not describe the critical image/cache advisories or Server Action denial-of-service as proven reachable in Cabrynt. Actual production build/version is unverified. The source-map processing path and platform mitigations also need verification.

Fix: update Next.js and matching eslint-config-next to a currently patched compatible release, regenerate the lockfile and verify sharp >=0.35.5 and source-map-js >=1.2.2. The audit suggested Next 16.4.6. Remove unused Zod or plan its compatible upgrade (audit suggests 4.6.7, a major-version change). Do not blindly run audit fix --force. Re-run audit, frontend lint/typecheck/build and relevant behavior tests before deployment.

.NET: current resolved backend assets produced no package advisory entries. Both test projects resolve System.Security.Cryptography.Pkcs and System.Security.Cryptography.Xml 10.0.10 with high advisories. Fresh isolated unit-test restore confirms these warnings and the normal warnings-as-errors build fails. They are test-graph findings, not proof that production executes the vulnerable operations. Update the owning dependency graph and re-run the default build. No current SharpCompress/MongoDB/HotChocolate reference appeared in backend assets; the old AGENTS.md dependency note is stale. Container OS/runtime and Python environments were not vulnerability-scanned.

Sources: [Next image advisory](https://github.com/vercel/next.js/security/advisories/GHSA-2464-fhr4-w9xw), [Next Server Action prerequisites](https://github.com/vercel/next.js/security/advisories/GHSA-p3m5-59mp-jv5r), [Zod advisory](https://github.com/advisories/GHSA-mrhx-c7xc-m3w5), [source-map-js advisory returned by npm](https://github.com/advisories/GHSA-68fv-2mgg-jv7q), [Pkcs advisory returned by NuGet](https://github.com/advisories/GHSA-846f-f764-76mx), [Xml advisory returned by NuGet](https://github.com/advisories/GHSA-r955-8q5j-3h83).

### F02 — High: login and registration lack application abuse controls
Evidence: Program.cs:122-139 configures only model-demo rate limiting; only ModelInsightsEndpoints.cs:56 applies it. AuthEndpoints.cs:14-105 has no limiter. AuthService.cs:71-96 has no failed-attempt tracking, backoff or lockout; User.cs has no such fields. Admin uses the same password-only login.

Impact: repeated password guesses/credential stuffing and expensive password-hash requests are unrestricted by this application. Registration can be automated. No external WAF or rate policy was verified.

Fix: layered per-account and per-client throttling/backoff, registration limits, safe failure messages, monitoring and MFA for administrators. Use trusted client-IP handling and a shared limiter if scaling. Acceptance: isolated tests show bounded attempts/429 or backoff, account-based protection survives IP changes, and ordinary sign-in still works.

### F03 — High: routing service inherits access to application secrets and cookie keys
Evidence: infra/modules/applications.bicep:41-74 grants one identity storage Blob Data Contributor plus vault-wide Secrets User and Crypto User. The same identity is attached to OSRM at 129-134, API at 180-184, migration job at 334-338. The vault stores database/admin secrets at 76-98; cookie keys reside in the storage account and use that vault key.

Impact: compromise of the lower-trust routing workload could access database/admin credentials and the protected authentication key material, widening the compromise to the API. This is confirmed in the template; live RBAC and identity attachments were not inspected. It requires initial workload compromise, not merely calling the routing endpoint.

Fix: remove OSRM's unnecessary identity or give it a separate minimal identity; separate migration and API identities; scope grants to specific secrets, key and storage container. Acceptance: OSRM cannot obtain/read those resources; API retains only required access.

### F04 — Medium: API connects as PostgreSQL administrator
Evidence: infra/modules/applications.bicep:24 builds the connection string using postgresAdministratorLogin; API 239-240 and migration job 377-378 share it. postgres.bicep:36 defines that account as server administrator.

Impact: any future SQL execution or API credential compromise has unnecessarily broad database privileges. SQL injection was not found in the reviewed LINQ repositories; this finding concerns blast radius.

Fix: separate runtime DML permissions from migration/schema ownership and server administration. Acceptance: runtime account can perform required app operations but cannot perform schema/admin operations or access unrelated databases. Verify live grants separately.

### F05 — Medium: stale or stolen cookies cannot be individually revoked
Evidence: Program.cs:154-186 has a two-hour sliding cookie without ValidatePrincipal/session store; AuthEndpoints.cs:86-101 embeds the role at login, and 107-111 only signs out the browser. Admin ticket endpoints trust that role without reloading the account.

Impact: changing/deleting an admin account or its role does not itself invalidate an issued ticket. A copied cookie can survive browser logout and be renewed with continued activity, absent a server-side revocation check/absolute lifetime. This requires possession of an existing valid cookie; no cookie theft was demonstrated.

Fix: server-side session IDs or an account security-version check, immediate invalidation on credential/role changes, and an absolute lifetime. Acceptance: replay after logout/revocation and access after demotion fail. [Microsoft cookie principal validation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0).

### F06 — Medium: database TLS does not authenticate the server
Evidence: infra/modules/applications.bicep:24 sets SSL Mode=Require;Trust Server Certificate=false. Backend assets resolve Npgsql 10.0.2. In Npgsql 8+, Require provides encryption without certificate verification; the latter flag does not make it VerifyFull.

Impact: an attacker able to intercept/redirect the database connection could impersonate the server. Private networking reduces exposure but does not replace server authentication. No interception was attempted.

Fix: SSL Mode=VerifyFull with the correct hostname and trusted CA. Acceptance: legitimate production connection succeeds and an untrusted certificate or mismatched hostname is rejected in an isolated test. [Npgsql TLS documentation](https://www.npgsql.org/doc/security.html), [changed Require semantics](https://www.npgsql.org/doc/release-notes/8.0.html).

### F07 — Medium: unlimited writes and unpaginated reads amplify abuse
Evidence: RideEndpoints.cs:11-81 and TicketEndpoints.cs:11-36 lack quotas/rate policies. RideRepository.cs:33-40, TicketRepository.cs:25-39 and TicketService.cs:129-133 load whole result sets. Public registration grants passenger access without email ownership verification. The template limits API to one replica (applications.bicep:311-314).

Impact: a self-created account can repeatedly invoke routing/model work and accumulate rides/tickets; large histories and the admin all-ticket listing amplify database/memory load. No load test was performed.

Fix: per-user plus global request/concurrency limits, bounded pagination, storage/creation quotas and cancellation propagation. Acceptance: repeated writes are bounded and list size never exceeds the configured page limit.

### F08 — Medium, live header gap: authenticated pages lack framing protection
Evidence: read-only HEAD responses on https://cabrynt.vercel.app/, /admin and /dashboard returned 200 with neither Content-Security-Policy nor X-Frame-Options. src/frontend/next.config.mjs:1-11 defines neither. Homepage has HSTS; X-Content-Type-Options was absent.

Impact: another site may frame the page and trick a signed-in user into UI actions. Actual authenticated browser exploitability was not tested; API cookie/third-party-cookie behavior affects it. A 200 page shell does not imply unauthorized access to protected API data.

Fix: CSP frame-ancestors 'none' (or an explicit legitimate allowlist), compatible X-Frame-Options and nosniff; add a tested CSP for scripts/connect/images separately. Acceptance: cross-origin framing of authenticated pages is blocked in a browser.

### F09 — Low: logout lacks CSRF protection
Evidence: AuthEndpoints.cs:107-111 accepts a bodyless POST, with no origin/token checks; production cookie is SameSite=None (Program.cs:161-166). CORS does not stop ordinary cross-origin form submissions from reaching this endpoint.

Impact: a foreign page can trigger logout where browser cookie rules permit it. This is not a demonstrated account takeover. JSON-bound writes, PATCH and DELETE require non-simple requests/preflights, so missing antiforgery alone is not proof that all writes are cross-site exploitable.

Fix: require a CSRF token/custom header and validate origins for state-changing authenticated calls. Acceptance: foreign simple POST to logout is rejected while the legitimate client works. Verify the complete browser flow, including allowed origins, in staging.

### F10 — Medium operational gap: changing bootstrap password does not rotate existing admin password
Evidence: Program.cs:218-243 reads/applies Admin:Password only when no admin exists. AdminAccountBootstrapper.cs:24-25 hashes it in that creation/promotion path. No password-change/reset endpoint was found.

Impact: changing the configured admin secret and restarting leaves an existing admin's old password valid. This can undermine incident response if treated as credential rotation.

Fix: document and implement an explicit authenticated/admin recovery rotation procedure which changes the stored hash and revokes sessions; do not automatically reset a live admin on every startup. Acceptance: old password and old sessions fail after rotation.

## Additional hardening and conditional risks
- Forwarded headers: HostingConfiguration.cs:27-30 clears all trusted proxy/network restrictions. Limiter integrity depends on Azure ingress sanitizing/appending headers and direct access being impossible. Verify actual chain before claiming a spoofing bypass; configure explicit trust where feasible.
- Deploy workflow: .github/workflows/deploy-production.yml:60-61 interpolates manual inputs directly into shell source. A crafted input could execute shell syntax under deployment credentials; requires workflow-dispatch permission and passing production environment gates. Move inputs through quoted environment variables and strictly validate image tags/digests. Pin third-party actions to reviewed SHAs and deploy immutable digests; SHA-looking tags alone are mutable. Check required CI and environment protections on GitHub.
- Container hardening: backend Dockerfile lacks a non-root USER; OSRM explicitly uses root; frontend runner also lacks USER. Review actual image user/capabilities, apply non-root/read-only restrictions compatible with model/cache volumes, and scan deployed image digests.
- Model provenance: TripDurationModelArtifactLoader.cs:72-79,120-129 compares the model hash against metadata downloaded from the same release. This detects corruption but does not defend against replacement of both assets by a compromised publisher. Pin an independently trusted hash/signature and bound download sizes. ModelPath bypasses artifact verification (33-36); keep that development override out of production. These URLs/paths are configuration-controlled, not a demonstrated user SSRF vector.
- Development exposure: compose.yaml:124-125,141-142 publishes PostgreSQL/pgAdmin without loopback binding. Bind to 127.0.0.1 for local-only use; actual host firewall exposure was not tested.
- Secret hygiene: .env is ignored and not currently tracked. A limited pattern scan found zero recognizable private keys/GitHub tokens/AWS IDs/Azure storage keys/JWT literals in tracked text. Local history filename checks found no .env/private-key paths. This is not an exhaustive history/entropy scan or evidence no secret ever leaked. The root Docker ignore lacks generic secret exclusions; frontend ignore omits bare .env. Tighten build contexts, especially for local builds, without claiming an existing leaked image.
- Registration explicitly reveals existing email addresses (AuthService.cs:31-35); login skips hash verification for unknown users (73-80). Consider enumeration resistance alongside throttling. Email normalization and verification are missing. Registration DbUpdateException handling returns ex.Message (AuthEndpoints.cs:49-51); use a generic response and internal logging. No concrete sensitive error payload was observed.

## Controls observed
Ride read/cancel and ticket read enforce ownership; passenger/admin endpoints require their corresponding roles. Registration assigns Passenger on the server. Reviewed repositories use EF LINQ rather than interpolated SQL. DTOs omit server-controlled price/owner/role fields; validators bound strings/enums and Porto coordinates. Passwords use ASP.NET PasswordHasher; cookies are HttpOnly and production Secure. CORS uses configured exact origins; production configuration rejects insecure origins. Template keeps PostgreSQL private and OSRM ingress internal, requires HTTPS at public API ingress, and uses persisted/encrypted cookie keys. Reviewed ticket rendering uses normal React text rendering; the chart HTML sink had no identified attacker-controlled input path. These are observed controls, not blanket immunity claims.

## Validation and coverage
- Read backend startup/auth, every endpoint class, ride/ticket services and repositories, user/profile lookup, validation, data protection, bootstrap, model download/integrity and route URL construction; inspected frontend auth/API/config and relevant rendering, infrastructure/containers and CI workflows.
- GitHub connector read succeeded; latest returned commit matches local HEAD. Live Azure/Vercel settings and deployed commit/image digests were not inspected.
- npm audit --omit=dev on copied lock/manifests: 1 critical-category and 3 high-category affected packages. Initial network failure was retried successfully. No install or lockfile mutation in the repository.
- dotnet list package --vulnerable --include-transitive --no-restore: test-graph alerts above; no backend alert entries. Fresh isolated restore confirmed test alerts.
- Normal isolated unit-test build: blocked by NU1903 vulnerability warnings treated as errors. Diagnostic isolated run with TreatWarningsAsErrors=false: 44 passed, 0 failed, 0 skipped. This does not make the normal build pass and is not a security exploit test.
- Integration tests were inspected, not run: their factory uses configurable PostgreSQL credentials and creates/deletes a database. No isolated database was established. Existing tests cover several ownership and role checks; add production-cookie/CSRF, revocation/demotion, login abuse, cross-user cancellation and pagination/quota regression tests when implementing fixes.
- Only harmless public HEAD requests were used. No production sign-ins, writes, scanning/fuzzing, or exploit attempts. No application source/configuration changed.

## Remaining verification / next work
1. Fix and retest F01-F06 first; update findings with commit and test evidence only after implementation is authorized.
2. Read live cloud identities/RBAC, database grants/TLS, network ingress, deployed versions and WAF/rate rules; compare against templates. Check GitHub branch/environment approvals and OIDC subject restrictions.
3. Establish an isolated staging database and disposable passenger/admin accounts. Reproduce the qualified findings safely and run integration/browser security checks.
4. Scan exact production container/runtime and Python dependency inventories, perform full historical secret scanning with redacted outputs, and verify backup restoration/monitoring/credential rotation.
5. Keep this report as the authoritative compact checkpoint; unresolved deployment/testing gaps must stay visible. Do not claim the site is fully secure after a source-only audit.

## Proposed remediation commits (2026-11-10; planning only)
History checked: GitHub's latest 15 returned commits match local recent history; latest remains 61055ed4. Commit timestamps are not push timestamps; individual push batches and deployed revisions were not established.
Relevant history: 8e65f81f introduced Azure topology/shared identity/admin DB connection; 9cabc10c introduced OIDC publish/deploy; e4d2a8d2 enabled production SameSite=None; b33c2f3b added admin promotion; 0ab53591 introduced production validation. Preserve useful behavior while hardening it.

Order / suggested commit / scope / execution ownership:
1. fix(deps): update vulnerable dependency graph — F01. Refresh patched frontend and .NET dependency resolutions; remove unused dependencies where verified; normal build, audits and tests must pass without disabling security warnings. I can implement and validate locally. Published deployment verification requires hosting access.
2. fix(ci): validate deployment inputs and gate image publishing — input env vars + strict validation, reviewed action SHAs, quality/security checks before publishing, immutable deployment references. I can implement/test repository changes; production-environment approvals, branch rules and OIDC trust inspection need GitHub/Azure settings access. Do not publish or deploy automatically during remediation.
3. fix(auth): throttle login and registration — F02. Configurable client/account controls, bounded tracking, generic errors and tests, plus proxy-trust verification. I can implement; account policy defaults can be proposed. Cloud ingress/header sanitation must be verified before declaring client-IP enforcement reliable. MFA enrollment/provider is a separate decision.
4. fix(auth): add revocable sessions and absolute expiry — F05. Prefer individually revocable DB-backed sessions to support copied-cookie invalidation at logout, account/role checks and absolute lifetime; add migration plus replay/logout/demotion tests. I can implement/test locally. User decides acceptable login duration and accepts one-time logout of old cookies. Migration deployment requires production access and an agreed rollout.
5. fix(auth): protect authenticated writes against CSRF — F09. Keep the current separate frontend/API hosting; add token acquisition and validation, protect logout and other writes, tests for rejected cross-origin forms. I can implement with existing configured origins. Need confirmation only if adding domains or changing to a same-origin/BFF topology. Test the real browser flow in staging.
6. fix(auth): add explicit administrator credential rotation — F10. Depend on revocable sessions; secure password change/recovery path, invalidate old sessions, document bootstrap-only semantics. I can implement/test. User must choose recovery ownership and MFA approach, and privately enter/enroll real credentials; do not send secrets in chat.
7. fix(infra): isolate workload identities and database privileges — F03/F04/F06. Remove unnecessary OSRM identity; isolate API/migration identities and resource grants; provision runtime/migration DB roles; use VerifyFull. I can prepare templates, provisioning scripts and tests. Live role/grant inventory, database hostname/trust configuration and controlled rollout require Azure/DB access. Template changes alone do not remove old RBAC assignments; explicitly inspect and remove obsolete grants during rollout. Do not rotate cookie key rings casually or interrupt migrations.
8. fix(api): paginate histories and bound resource creation — F07. Update API and frontend together; cap pages, per-user/global work and writes; test cross-user cancel/reads plus limits. I can implement/test. Need product decision on quotas, retention/deletion and whether legitimate external clients use the existing list response shape. Proposed starting defaults can be configurable; avoid silently deleting data.
9. fix(web): add framing protection and safe headers — F08. Deny framing, add nosniff/referrer policy; test Next config and browser behavior. I can complete with a default of no embedding. User only needs to identify any intended embedding partner. A full CSP should be staged separately and tested against maps/analytics and actual API origins.
10. chore(security): harden containers and model supply chain — non-root users, secret-safe build contexts, local loopback bindings, independently pinned model hash, bounded downloads; scan image/runtime and Python inventories. I can implement and test locally subject to local container-tool availability. Actual deployed digests, mounted-volume permissions and release provenance need cloud access; exact trusted model hash should be derived from the selected verified release, not guessed.

No new feature or production setting is authorized by this plan. Code implementation, commits, pushes and releases remain pending user instruction.
Readiness decisions/data: current hosting origins (already documented; verify rather than ask again); Azure/GitHub settings access; disposable staging environment/accounts; login lifetime and old-session invalidation acceptance; usage/retention quotas; admin recovery/MFA ownership; any intentional framing or external API consumers. Prefer connected access or private local configuration over pasting secrets. I can establish an isolated local PostgreSQL test environment if Docker is available, so user need not supply production DB credentials for ordinary integration tests.
Closure: each implementation commit should update finding status and evidence; distinguish locally tested fix from deployed-and-verified fix. Recommended first batch is 1-3, then session/CSRF/rotation 4-6, cloud isolation 7, resource limits/headers/container hardening 8-10. Cloud inventory can happen before/in parallel with repository implementation once access is available.

Implementation commits supersede the earlier planning-only authorization. No production rollout was performed.
