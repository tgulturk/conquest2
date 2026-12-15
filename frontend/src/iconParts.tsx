import type { ReactNode } from 'react'

export const wall = '#cbd5e1'
export const stone = '#94a3b8'
export const timber = '#64748b'
export const roof = '#dc2626'
export const dark = '#0f172a'
export const gold = '#eab308'
export const metal = '#c3c9cf'

export function Icon({ children }: { children: ReactNode }) {
  return (
    <svg className="icon" viewBox="0 0 48 48" aria-hidden="true" stroke={dark} strokeWidth="1.5" strokeLinejoin="round">
      {children}
    </svg>
  )
}

/** Walls and a pitched roof, which most buildings share. */
export function House({ walls = wall, top = roof }: { walls?: string; top?: string }) {
  return (
    <>
      <path d="M9 24h30v18H9z" fill={walls} />
      <path d="M4 25 24 8l20 17z" fill={top} />
      <path d="M20 42V31h8v11z" fill={dark} />
    </>
  )
}
