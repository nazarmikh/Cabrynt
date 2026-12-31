const API_BASE_URL = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5113"

export class ApiError extends Error {
  status: number
  data?: unknown

  constructor(message: string, status: number, data?: unknown) {
    super(message)
    this.name = "ApiError"
    this.status = status
    this.data = data
  }
}

async function parseResponse(response: Response) {
  if (response.status === 204) {
    return null
  }

  const contentType = response.headers.get("content-type") ?? ""

  if (contentType.includes("json")) {
    const raw = await response.text()
    return raw ? JSON.parse(raw) : null
  }

  const text = await response.text()
  return text || null
}

function extractErrorMessage(data: unknown, fallback: string): string {
  if (typeof data === "object" && data !== null) {
    const record = data as Record<string, unknown>

    if (typeof record.message === "string" && record.message.trim().length > 0) {
      return record.message
    }

    if (typeof record.errors === "object" && record.errors !== null) {
      for (const value of Object.values(record.errors as Record<string, unknown>)) {
        if (Array.isArray(value) && typeof value[0] === "string" && value[0].trim().length > 0) {
          return value[0]
        }
      }
    }

    if (typeof record.detail === "string" && record.detail.trim().length > 0) {
      return record.detail
    }

    if (typeof record.title === "string" && record.title.trim().length > 0) {
      return record.title
    }
  }

  return fallback
}

let csrfToken: Promise<string> | undefined

async function getCsrfToken(): Promise<string> {
  csrfToken ??= fetch(`${API_BASE_URL}/api/public/auth/csrf`, {
    credentials: "include",
    cache: "no-store",
  }).then(async (response) => {
    if (!response.ok) throw new ApiError("Unable to initialize request protection", response.status)
    const data = await response.json() as { token: string }
    return data.token
  }).catch((error: unknown) => {
    csrfToken = undefined
    throw error
  })
  return csrfToken
}

export async function apiRequest<T>(
  path: string,
  init: RequestInit = {}
): Promise<T> {
  const headers = new Headers(init.headers)

  if (init.body && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json")
  }

  if (!headers.has("Accept")) {
    headers.set("Accept", "application/json")
  }

  const method = (init.method ?? "GET").toUpperCase()
  if (!["GET", "HEAD", "OPTIONS"].includes(method)) {
    headers.set("X-CSRF-TOKEN", await getCsrfToken())
  }

  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers,
    credentials: "include",
  })

  // Tokens are tied to the authenticated identity; refresh after any login/logout.
  if (path === "/api/public/auth/login" || path === "/api/public/auth/logout") csrfToken = undefined

  const data = await parseResponse(response)

  if (!response.ok) {
    const message = extractErrorMessage(data, response.statusText || "Request failed")

    throw new ApiError(message, response.status, data)
  }

  return data as T
}
