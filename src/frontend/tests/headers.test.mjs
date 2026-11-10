import test from "node:test"
import assert from "node:assert/strict"
import config from "../next.config.mjs"

test("all frontend routes reject framing and MIME sniffing", async () => {
  const rules = await config.headers()
  const rule = rules.find(rule => rule.source === "/:path*")
  assert.ok(rule)
  const headers = Object.fromEntries(rule.headers.map(({ key, value }) => [key, value]))
  assert.match(headers["Content-Security-Policy"], /frame-ancestors 'none'/)
  assert.equal(headers["X-Frame-Options"], "DENY")
  assert.equal(headers["X-Content-Type-Options"], "nosniff")
  assert.equal(headers["Referrer-Policy"], "strict-origin-when-cross-origin")
})
