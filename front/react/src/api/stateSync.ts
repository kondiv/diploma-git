import { onApiSessionReset } from './client';

export type StateChangeKind = 'Group' | 'Document' | 'Invitation' | 'DocumentComment';
export interface StateChangedEvent {
  id: string;
  kind: StateChangeKind;
  changedAtUtc: string;
}

const listeners = new Set<(kind: StateChangeKind | 'Reconnect') => void>();
const seen = new Set<string>();
onApiSessionReset(() => seen.clear());

export function subscribeStateChanges(listener: (kind: StateChangeKind | 'Reconnect') => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

export function receiveStateChange(event: StateChangedEvent) {
  if (!event || typeof event.id !== 'string' || !['Group', 'Document', 'Invitation', 'DocumentComment'].includes(event.kind)) return;
  if (seen.has(event.id)) return;
  // Bounded deduplication. Older repeats remain harmless HTTP invalidations.
  if (seen.size >= 1000) seen.delete(seen.values().next().value!);
  seen.add(event.id);
  for (const listener of listeners) listener(event.kind);
}

export function restoreStateAfterConnect() {
  for (const listener of listeners) listener('Reconnect');
}
