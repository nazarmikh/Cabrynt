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

test("extracts ProblemDetails validation errors, detail messages, and handles 204 responses", async () => {
  const originalFetch = globalThis.fetch
  globalThis.fetch = async (url) => {
    if (url.endsWith("/validation")) {
      return new Response(
        JSON.stringify({
          title: "One or more validation errors occurred.",
          errors: { Subject: ["Ticket subject cannot exceed 200 characters."] },
        }),
        { status: 400, headers: { "content-type": "application/problem+json" } }
      )
    }
    if (url.endsWith("/detail")) {
      return new Response(
        JSON.stringify({
          title: "An error occurred",
          detail: "Service temporarily unavailable.",
        }),
        { status: 500, headers: { "content-type": "application/problem+json" } }
      )
    }
    if (url.endsWith("/empty")) {
      return new Response(null, { status: 204 })
    }
    return Response.json({ token: "test-token" })
  }
  try {
    const { apiRequest } = await import("../lib/api.ts?problem-details")
    await assert.rejects(
      apiRequest("/validation"),
      (err) => err.status === 400 && err.message === "Ticket subject cannot exceed 200 characters."
    )
    await assert.rejects(
      apiRequest("/detail"),
      (err) => err.status === 500 && err.message === "Service temporarily unavailable."
    )
    const emptyResult = await apiRequest("/empty")
    assert.equal(emptyResult, null)
  } finally { globalThis.fetch = originalFetch }
})
