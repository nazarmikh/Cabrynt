import test from "node:test"
import assert from "node:assert/strict"

test("concurrent writes share handshake, then login changes invalidate the token", async () => {
  const originalFetch = globalThis.fetch
  const calls = []
  let tokenCount = 0
  globalThis.fetch = async (url, init) => {
    calls.push({ url, init })
    if (url.endsWith("/csrf")) return Response.json({ token: `token-${++tokenCount}` })
    return Response.json({ ok: true })
  }
  try {
    const { apiRequest } = await import("../lib/api.ts?handshake")
    await Promise.all([apiRequest("/api/public/auth/login", { method: "POST", body: "{}" }), apiRequest("/api/public/auth/register", { method: "POST", body: "{}" })])
    assert.equal(tokenCount, 1)
    for (const { init } of calls.filter(c => !c.url.endsWith("/csrf"))) {
      assert.equal(init.headers.get("X-CSRF-TOKEN"), "token-1")
      assert.equal(init.credentials, "include")
    }
    await apiRequest("/api/public/auth/logout", { method: "POST" })
    assert.equal(tokenCount, 2)
    assert.equal(calls.at(-1).init.headers.get("X-CSRF-TOKEN"), "token-2")
    await apiRequest("/api/public/auth/me")
    assert.equal(tokenCount, 2)
  } finally { globalThis.fetch = originalFetch }
})

test("failed CSRF initialization sends no write and can be retried", async () => {
  const originalFetch = globalThis.fetch
  let writes = 0
  let fail = true
  globalThis.fetch = async (url) => {
    if (url.endsWith("/csrf")) return fail ? new Response(null, { status: 503 }) : Response.json({ token: "retry-token" })
    writes++
    return Response.json({ ok: true })
  }
  try {
    const { apiRequest } = await import("../lib/api.ts?retry")
    await assert.rejects(apiRequest("/api/public/auth/logout", { method: "POST" }))
    assert.equal(writes, 0)
    fail = false
    await apiRequest("/api/public/auth/logout", { method: "POST" })
    assert.equal(writes, 1)
  } finally { globalThis.fetch = originalFetch }
})
