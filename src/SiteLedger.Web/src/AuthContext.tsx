import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react';
import { API_BASE_URL, apiRequest, bindSessionListener, loadStoredSession, saveStoredSession } from './api';
import type { AuthSession, SiteItem } from './types';

interface AuthContextValue {
  session: AuthSession | null;
  sites: SiteItem[];
  selectedSiteId: string | null;
  selectedSite: SiteItem | null;
  loadingSites: boolean;
  setSelectedSiteId: (id: string) => void;
  login: (companyCode: string, identifier: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  refreshSites: () => Promise<void>;
}

const SITE_KEY = 'siteledger.selectedSiteId';
const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(() => loadStoredSession());
  const [sites, setSites] = useState<SiteItem[]>([]);
  const [selectedSiteId, setSelectedSiteIdState] = useState<string | null>(() => localStorage.getItem(SITE_KEY));
  const [loadingSites, setLoadingSites] = useState(false);

  useEffect(() => {
    bindSessionListener((next) => setSession(next));
    return () => bindSessionListener(null);
  }, []);

  const setSelectedSiteId = useCallback((id: string) => {
    setSelectedSiteIdState(id);
    localStorage.setItem(SITE_KEY, id);
  }, []);

  const refreshSites = useCallback(async () => {
    if (!loadStoredSession()) {
      setSites([]);
      return;
    }
    setLoadingSites(true);
    try {
      const list = await apiRequest<SiteItem[]>('/api/sites');
      setSites(list);
      setSelectedSiteIdState((prev) => {
        const match = list.find((s) => s.id === prev);
const preferred = list.find((s) => s.status === 'Active') ?? list[0];
const next = match ? match.id : (preferred?.id ?? null);
        if (next) localStorage.setItem(SITE_KEY, next);
        else localStorage.removeItem(SITE_KEY);
        return next;
      });
    } finally {
      setLoadingSites(false);
    }
  }, []);

  useEffect(() => {
    if (session?.accessToken) {
      void refreshSites();
    } else {
      setSites([]);
    }
  }, [session?.user.id, session?.company.id, refreshSites]);

  const login = useCallback(async (companyCode: string, identifier: string, password: string) => {
    const res = await fetch(`${API_BASE_URL}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ companyCode, identifier, password })
    });

    if (!res.ok) {
      throw new Error(res.status === 401 ? 'Invalid company code, identifier, or password.' : `Login failed (${res.status}).`);
    }

    const data = (await res.json()) as AuthSession;
    saveStoredSession(data);
  }, []);

  const logout = useCallback(async () => {
    const current = loadStoredSession();
    if (current?.refreshToken) {
      try {
        await apiRequest('/api/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken: current.refreshToken })
        }, false);
      } catch {
        // Proceed with local sign-out even if server session already expired
      }
    }
    saveStoredSession(null);
    setSites([]);
    setSelectedSiteIdState(null);
    localStorage.removeItem(SITE_KEY);
  }, []);

  const selectedSite = sites.find((s) => s.id === selectedSiteId) ?? null;

  return (
    <AuthContext.Provider
      value={{
        session,
        sites,
        selectedSiteId,
        selectedSite,
        loadingSites,
        setSelectedSiteId,
        login,
        logout,
        refreshSites
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}