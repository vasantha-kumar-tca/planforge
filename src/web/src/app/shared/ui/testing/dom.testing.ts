/**
 * Spec helper (excluded from the application build): returns the first element matching
 * `selector` as the given element type, or fails the test with a clear message.
 */
export function requireElement<T extends Element>(
  root: ParentNode,
  selector: string,
  type: abstract new () => T,
): T {
  const element = root.querySelector(selector);
  if (!(element instanceof type)) {
    throw new Error(`Expected a ${type.name} matching "${selector}", but found none.`);
  }
  return element;
}
