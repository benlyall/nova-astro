// What the Plan tab says about a plan's frames.

import type { SequenceRow } from './types'

/** "45 s", "12 min", "3 h 05 min" */
export function duration(seconds: number): string {
  if (seconds < 60) return `${Math.round(seconds)} s`
  const minutes = Math.round(seconds / 60)
  const h = Math.floor(minutes / 60)
  return h > 0 ? `${h} h ${String(minutes % 60).padStart(2, '0')} min` : `${minutes} min`
}

/** Frames and exposure time of the rows that are on. */
export function enabledTotals(rows: SequenceRow[]): { frames: number; seconds: number } {
  const on = rows.filter((r) => r.enabled)
  return {
    frames: on.reduce((n, r) => n + (r.count || 0), 0),
    seconds: on.reduce((n, r) => n + (r.count || 0) * (r.exposureSeconds || 0), 0),
  }
}

/** A target's colour, so its card stands apart from the next one's (reds in night mode). */
export const targetTint = (index: number) =>
  `var(${['--kind-camera', '--kind-guider', '--kind-mount', '--kind-filterwheel'][index % 4]})`

/** "cool to -10 °C, guide" as a sentence, leaving out what's off. */
export function sentence(parts: (string | false | null | undefined)[]): string {
  const text = parts.filter(Boolean).join(', ')
  return text.charAt(0).toUpperCase() + text.slice(1)
}
