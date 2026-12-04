import type { ReactNode } from 'react'
import type { TxStatus } from '../api'

export function ErrorBox({ message }: { message: string | null }) {
  return message ? <div role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">{message}</div> : null
}

export function SuccessBox({ message }: { message: string | null }) {
  return message ? <div className="rounded-lg bg-emerald-50 px-3 py-2 text-sm text-emerald-700">{message}</div> : null
}

export function StatusBadge({ status }: { status: TxStatus }) {
  const style = status === 'Completed' ? 'bg-emerald-100 text-emerald-700' : 'bg-red-100 text-red-700'
  return <span className={`rounded-full px-2 py-0.5 text-xs font-medium ${style}`}>{status === 'Completed' ? 'Başarılı' : 'Başarısız'}</span>
}

export const typeLabel = { Deposit: 'Para yatırma', Withdraw: 'Para çekme', Transfer: 'Transfer' } as const

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="block"><span className="label">{label}</span>{children}</label>
}

export function Loading() { return <p className="text-sm text-slate-500">Yükleniyor…</p> }
