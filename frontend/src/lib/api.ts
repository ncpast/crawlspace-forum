import type { ApiResult } from "./types";

export const RATE_LIMIT_MESSAGE = "You are posting too fast. Chill.";

export class RateLimitError extends Error {
    constructor() {
        super(RATE_LIMIT_MESSAGE);
    }
}

// const API_URL = process.env.API_URL ?? 'http://localhost:8000'
const BASE = import.meta.env.SSR
  ? (process.env.API_URL ?? "http://localhost:8000")
  : "/api";

export async function apiGet<T>(path: string): Promise<T | null> {
  const res = await fetch(`${BASE}${path}`);
  if (res.status === 404 || res.status === 401) return null;
  if (res.status === 429) throw new RateLimitError();
  if (!res.ok) throw new Error(`API ${res.status} on ${path}`);
  return res.json() as Promise<T>;
}

export async function apiPost<T>(
  path: string,
  data: unknown,
): Promise<ApiResult<T>> {
  let res: Response;
  try {
    res = await fetch(`${BASE}${path}`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(data),
    });
  } catch {
    return { ok: false, error: "Couldn't reach the server." };
  }

  if (res.ok) {
    if (res.status === 204) {
      return {ok: true, data: undefined as T};
    }
    const created = (await res.json()) as T;
    return { ok: true, data: created };
  }

  if (res.status === 400 || res.status === 401 || res.status === 409) {
    const body = await res.json().catch(() => null);
    return { ok: false, error: body?.message ?? "Invalid input.", status: res.status };
  }

  if (res.status === 404) {
    return { ok: false, error: "This board or thread no longer exists.", status: res.status };
  }
  if (res.status === 429) {
      return { ok: false, error: RATE_LIMIT_MESSAGE, status: res.status };
  }

  return { ok: false, error: "Something went wrong. Try again.", status: res.status };
}

export const getHealth = () => apiGet<{ status: string }>("/health");
