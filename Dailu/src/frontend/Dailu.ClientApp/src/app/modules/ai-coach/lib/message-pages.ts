/**
 * Merges an older page (from scroll-up) in front of what's already loaded: chronological order,
 * no duplicates. A message can appear in both when the newest page was loaded while a reply was
 * being saved, so the loaded copy wins.
 */
export function prependOlder<T extends { id: string }>(loaded: readonly T[], older: readonly T[]): T[] {
  const loadedIds = new Set(loaded.map((m) => m.id));
  return [...older.filter((m) => !loadedIds.has(m.id)), ...loaded];
}

/** The `before` cursor for the next older page: the oldest saved message, or null when none. */
export function oldestSavedId<T extends { id: string; saved: boolean }>(messages: readonly T[]): string | null {
  return messages.find((m) => m.saved)?.id ?? null;
}
