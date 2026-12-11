/** One option of a radio group or checkbox list (design system, "Choice group"). */
export interface ChoiceOption {
  readonly value: string;
  readonly label: string;
  /** One sentence on the consequence, or why the option is disabled. Tied to the input by `aria-describedby`. */
  readonly hint?: string | null;
  /** A short fact after the label, for example "3 members". */
  readonly trailing?: string | null;
  readonly disabled?: boolean;
}
