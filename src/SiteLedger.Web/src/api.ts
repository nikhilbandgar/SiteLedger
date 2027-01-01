import type { AuthSession } from './types';

export const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '')
  ?? 'http://localhost:5261';

const SESSION_KEY = 'siteledger.session';

type SessionListener = (session: AuthSession | null) => void;
let sessionListener: SessionListener | null = null;
let refreshPromise: Promise<string | null> | null = null;

export function bindSessionListener(listener: SessionListener | null): void {
  sessionListener = listener;
}

export function loadStoredSession(): AuthSession | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    return raw ? (JSON.parse(raw) as AuthSession) : null;
  } catch {
    return null;
  }
}

export function saveStoredSession(session: AuthSession | null): void {
  if (session) {
    localStorage.setItem(SESSION_KEY, JSON.stringify(session));
  } else {
    localStorage.removeItem(SESSION_KEY);
  }
  sessionListener?.(session);
}

async function refreshAccessToken(): Promise<string | null> {
  if (refreshPromise) return refreshPromise;

  const current = loadStoredSession();
  if (!current?.refreshToken) {
    saveStoredSession(null);
    return null;
  }

  refreshPromise = (async () => {
    try {
      const res = await fetch(`${API_BASE_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: current.refreshToken })
      });

      if (!res.ok) {
        saveStoredSession(null);
        return null;
      }

      const data = (await res.json()) as {
        accessToken: string;
        accessTokenExpiresAtUtc: string;
        refreshToken: string;
      };

      const updated: AuthSession = {
        ...current,
        accessToken: data.accessToken,
        accessTokenExpiresAtUtc: data.accessTokenExpiresAtUtc,
        refreshToken: data.refreshToken
      };
      saveStoredSession(updated);
      return updated.accessToken;
    } catch {
      return null;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

async function extractErrorMessage(res: Response): Promise<string> {
  try {
    const text = await res.text();
    if (!text) return `Request failed (${res.status})`;
    const json = JSON.parse(text) as {
      error?: string;
      title?: string;
      detail?: string;
      errors?: Record<string, string[]>;
    };
    if (json.error) return json.error;
    if (json.errors) {
      const first = Object.values(json.errors).flat()[0];
      if (first) return first;
    }
    return json.detail ?? json.title ?? `Request failed (${res.status})`;
  } catch {
    return `Request failed (${res.status})`;
  }
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit = {},
  allowAuthRetry = true
): Promise<T> {
  const session = loadStoredSession();
  const headers = new Headers(options.headers);
  if (session?.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`);
  }
  // if (options.body && !headers.has('Content-Type')) {
  //   headers.set('Content-Type', 'application/json');
  // }
  if (options.body && !(options.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const res = await fetch(`${API_BASE_URL}${path}`, { ...options, headers });

  if (res.status === 401 && allowAuthRetry && session?.refreshToken) {
    const newToken = await refreshAccessToken();
    if (newToken) {
      return apiRequest<T>(path, options, false);
    }
  }

  if (!res.ok) {
    throw new Error(await extractErrorMessage(res));
  }

  if (res.status === 204) {
    return undefined as T;
  }

  const contentType = res.headers.get('content-type') ?? '';
  if (contentType.includes('application/json')) {
    return (await res.json()) as T;
  }
  return undefined as T;
}

async function fetchProtectedResponse(path: string): Promise<Response> {
  const performFetch = async (token?: string) => {
    const headers = new Headers();
    if (token) headers.set('Authorization', `Bearer ${token}`);
    return fetch(`${API_BASE_URL}${path}`, { headers });
  };

  const session = loadStoredSession();
  let res = await performFetch(session?.accessToken);

  if (res.status === 401 && session?.refreshToken) {
    const newToken = await refreshAccessToken();
    if (newToken) {
      res = await performFetch(newToken);
    }
  }

  if (!res.ok) {
    throw new Error(await extractErrorMessage(res));
  }

  return res;
}

export async function downloadProtectedFile(path: string, fallbackName: string): Promise<void> {
  const res = await fetchProtectedResponse(path);
  const disposition = res.headers.get('Content-Disposition') ?? '';
  const utf8Match = disposition.match(/filename\*=UTF-8''([^;]+)/i);
  const plainMatch = disposition.match(/filename="?([^";]+)"?/i);
  const fileName = utf8Match
    ? decodeURIComponent(utf8Match[1])
    : (plainMatch?.[1] ?? fallbackName);

  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

export async function openProtectedFile(path: string, fallbackName: string): Promise<void> {
  const res = await fetchProtectedResponse(path);
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const tab = window.open(url, '_blank');
  if (tab) {
    // Clear opener manually because 'noopener' forces window.open() to return null
    tab.opener = null;
  } else {
    const a = document.createElement('a');
    a.href = url;
    a.download = fallbackName;
    document.body.appendChild(a);
    a.click();
    a.remove();
  }
  window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

export async function fetchProtectedBlob(path: string): Promise<Blob> {
  // Reuse the same authenticated fetch logic already inside downloadProtectedFile(path, filename)
  // and return `await res.blob()` instead of creating an <a> download element.
  const res = await fetchProtectedResponse(path);
  return await res.blob();
  
}