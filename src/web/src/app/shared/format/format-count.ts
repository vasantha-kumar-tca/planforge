/** "1 project", "3 projects": the count with the singular or plural noun, for summaries and messages. */
export function formatCount(count: number, singular: string, plural: string): string {
  return `${String(count)} ${count === 1 ? singular : plural}`;
}
