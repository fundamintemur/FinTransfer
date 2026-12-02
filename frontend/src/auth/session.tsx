import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import {
  forgetSession,
  getCurrentUser,
  hasSessionHint,
  rememberSession,
  refreshAccessToken,
  setAccessToken,
  setCurrentUser,
  setSessionLostHandler,
} from "../api/client.ts";
import { login as loginRequest, logout as logoutRequest, register as registerRequest } from "../api/endpoints.ts";
import type { CurrentUser } from "../api/types.ts";

type SessionValue = {
  user: CurrentUser | null;
  ready: boolean;
  login: (email: string, password: string) => Promise<void>;
  register: (firstName: string, lastName: string, email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  replaceUser: (user: CurrentUser) => void;
};

const SessionContext = createContext<SessionValue | null>(null);

export function SessionProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [ready, setReady] = useState(false);

  useEffect(() => {
    setSessionLostHandler(() => {
      setUser(null);
      setAccessToken(null);
      setCurrentUser(null);
      forgetSession();
    });
    const restore = hasSessionHint() ? refreshAccessToken() : Promise.resolve(null);
    restore.then(() => setUser(getCurrentUser())).finally(() => setReady(true));
    return () => setSessionLostHandler(null);
  }, []);

  const value = useMemo<SessionValue>(() => {
    return {
      user,
      ready,
      async login(email, password) {
        const session = await loginRequest(email, password);
        setAccessToken(session.accessToken);
        setCurrentUser(session.user);
        rememberSession();
        setUser(session.user);
      },
      async register(firstName, lastName, email, password) {
        const session = await registerRequest(firstName, lastName, email, password);
        setAccessToken(session.accessToken);
        setCurrentUser(session.user);
        rememberSession();
        setUser(session.user);
      },
      async logout() {
        try {
          await logoutRequest();
        } finally {
          setAccessToken(null);
          setCurrentUser(null);
          forgetSession();
          setUser(null);
        }
      },
      replaceUser(next) {
        setCurrentUser(next);
        setUser(next);
      },
    };
  }, [ready, user]);

  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession() {
  const value = useContext(SessionContext);
  if (!value) {
    throw new Error("Oturum sağlayıcısı eksik.");
  }
  return value;
}
