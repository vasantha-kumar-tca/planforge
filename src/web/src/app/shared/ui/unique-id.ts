let lastId = 0;

/** Returns an id that is unique in the document, for linking labels, hints and dialog titles. */
export function nextUniqueId(prefix: string): string {
  lastId += 1;
  return `${prefix}-${String(lastId)}`;
}
