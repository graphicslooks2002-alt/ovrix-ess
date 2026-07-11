import { createContext, useContext, useState, type ReactNode } from 'react'
import { api, auth } from './api'

export interface Session {
  token: string
  username: string
  fullName: string
  role: string
  branchId: string | null
}

interface AuthCtx {
  session: Session | null
  login: (username: string, password: string) => Promise<void>
  logout: () => void
}

const Ctx = createContext<AuthCtx>(null!)
const KEY = 'ovrix_session'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => {
    const raw = localStorage.getItem(KEY)
    return raw ? (JSON.parse(raw) as Session) : null
  })

  async function login(username: string, password: string) {
    const s = await api.post<Session>('/api/auth/login', { username, password })
    auth.token = s.token
    localStorage.setItem(KEY, JSON.stringify(s))
    setSession(s)
  }

  function logout() {
    auth.token = null
    localStorage.removeItem(KEY)
    setSession(null)
  }

  return <Ctx.Provider value={{ session, login, logout }}>{children}</Ctx.Provider>
}

export const useAuth = () => useContext(Ctx)
