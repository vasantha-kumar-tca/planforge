/**
 * The suggestions to show for the typed text, case-insensitive: those that start with it first,
 * then those that merely contain it, each group in the order given. Empty text matches all.
 */
export function matchingSuggestions(
  suggestions: readonly string[],
  typed: string,
): readonly string[] {
  const needle = typed.trim().toLowerCase();
  if (needle === '') {
    return suggestions;
  }
  const startsWith = suggestions.filter((item) => item.toLowerCase().startsWith(needle));
  const contains = suggestions.filter(
    (item) => !startsWith.includes(item) && item.toLowerCase().includes(needle),
  );
  return [...startsWith, ...contains];
}
