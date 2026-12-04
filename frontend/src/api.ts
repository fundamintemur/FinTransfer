import axios, { AxiosError } from 'axios'

export type Role = 'Customer' | 'Admin'
export type TxType = 'Deposit' | 'Withdraw' | 'Transfer'
export type TxStatus = 'Completed' | 'Failed'

export interface AuthResponse { token: string; expiresAt: string; email: string; role: Role; customerId: string | null }
export interface Customer { id: string; firstName: string; lastName: string; email: string; phone: string | null; createdAt: string }
export interface Account { id: string; accountNumber: string; customerId: string; customerName: string; currency: string; balance: number; isActive: boolean; createdAt: string }
export interface Entry { accountId: string; accountNumber: string; direction: 'Debit' | 'Credit'; amount: number; balanceAfter: number }
export interface Transaction {
  id: string; referenceNumber: string; type: TxType; status: TxStatus; amount: number; currency: string
  sourceAccountNumber: string | null; destinationAccountNumber: string | null
  description: string | null; failureReason: string | null; createdAt: string; entries: Entry[]
}
export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number }
export interface CurrencyTotals { currency: string; totalInflow: number; totalOutflow: number; netFlow: number; internalTransferVolume: number; successfulCount: number; failedCount: number }
export interface ReportSummary { successfulCount: number; failedCount: number; totals: CurrencyTotals[] }
export interface PeriodReport { startDate: string; endDate: string; timeZone: string; summary: ReportSummary }
export interface AccountReport extends PeriodReport { accountId: string; accountNumber: string; currency: string }

const TOKEN_KEY = 'fts_session'

export interface Session { token: string; expiresAt: string; email: string; role: Role; customerId: string | null }

export function loadSession(): Session | null {
  try {
    const raw = sessionStorage.getItem(TOKEN_KEY)
    if (!raw) return null
    const stored = JSON.parse(raw) as Session
    return new Date(stored.expiresAt) > new Date() ? stored : null
  } catch { return null }
}
export function saveSession(session: Session | null) {
  if (session) sessionStorage.setItem(TOKEN_KEY, JSON.stringify(session))
  else sessionStorage.removeItem(TOKEN_KEY)
}

// API istemcisi: her isteğe JWT ekler. 401 gelirse (giriş denemesi hariç) oturumu kapatırız.
export const http = axios.create({ baseURL: '/api' })

http.interceptors.request.use((config) => {
  const session = loadSession()
  if (session) config.headers.Authorization = `Bearer ${session.token}`
  return config
})

let onUnauthorized: () => void = () => {}
export const setUnauthorizedHandler = (handler: () => void) => { onUnauthorized = handler }

http.interceptors.response.use(
  (response) => response,
  (error: AxiosError) => {
    // Giriş denemesindeki 401 "oturum bitti" değil, "hatalı şifre" demektir.
    if (error.response?.status === 401 && !error.config?.url?.startsWith('/auth/')) onUnauthorized()
    return Promise.reject(error)
  },
)

export function errorMessage(err: unknown): string {
  if (axios.isAxiosError(err)) {
    const problem = err.response?.data as { title?: string; errors?: Record<string, string[]> } | undefined
    if (problem?.errors) return Object.values(problem.errors).flat().join(' ')
    if (problem?.title) return problem.title
    if (err.response?.status === 429) return 'Çok fazla deneme yapıldı. Biraz bekleyip tekrar deneyin.'
    if (!err.response) return 'Sunucuya ulaşılamadı.'
  }
  return 'Beklenmedik bir sorun oluştu, lütfen tekrar deneyin.'
}

export const money = (value: number, currency: string) =>
  new Intl.NumberFormat('tr-TR', { style: 'currency', currency }).format(value)

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' })
