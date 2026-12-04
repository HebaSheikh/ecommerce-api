export type ToastKind = 'info' | 'error'
export type ToastItem = { id: number; kind: ToastKind; text: string }

let nextId = 1
let pushToast: (item: ToastItem) => void = () => undefined

/** Fire-and-forget toast. Rendered by <ToastHost /> in ui.tsx, announced via aria-live. */
export function toast(text: string, kind: ToastKind = 'info') {
  pushToast({ id: nextId++, kind, text })
}

export function registerToastSink(fn: (item: ToastItem) => void) {
  pushToast = fn
}

export function unregisterToastSink() {
  pushToast = () => undefined
}

export function errorText(err: unknown, fallback: string): string {
  return err instanceof Error ? err.message : fallback
}

/** The API returns UTC timestamps; EF/SQLite may drop the Z suffix, which Date would parse as local time. */
export function parseUtc(iso: string): Date {
  return new Date(iso.endsWith('Z') ? iso : iso + 'Z')
}
