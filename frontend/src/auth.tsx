import { createContext, useContext, useEffect, useState, type ReactNode } from 'react'
import { loadSession, saveSession, setUnauthorizedHandler, type Session } from './api'

interface AuthContextValue { session: Session | null; signIn: (s: Session) => void; signOut: () => void }
const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(loadSession)

  const signIn = (s: Session) => { saveSession(s); setSession(s) }
  const signOut = () => { saveSession(null); setSession(null) }

  useEffect(() => { setUnauthorizedHandler(signOut) }, [])

  return <AuthContext.Provider value={{ session, signIn, signOut }}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('AuthProvider eksik')
  return ctx
}
