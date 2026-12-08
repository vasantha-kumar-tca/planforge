import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';

/** Spec helpers (excluded from the application build) for the select and combobox fields. */

async function settle(): Promise<void> {
  await TestBed.inject(ApplicationRef).whenStable();
}

/** The control that has `role="combobox"` inside an `rm-select-field` or `rm-combobox-field`. */
export function comboboxOf(field: HTMLElement): HTMLElement {
  const combobox = field.querySelector<HTMLElement>('[role="combobox"]');
  if (combobox === null) {
    throw new Error('Expected an element with role="combobox" in the field.');
  }
  return combobox;
}

function listboxOf(field: HTMLElement): HTMLElement | null {
  return field.querySelector<HTMLElement>('[role="listbox"]');
}

/** Presses a key on the field's control and waits for the view to settle. */
export async function pressKey(
  field: HTMLElement,
  key: string,
  modifiers: KeyboardEventInit = {},
): Promise<KeyboardEvent> {
  const event = new KeyboardEvent('keydown', {
    key,
    bubbles: true,
    cancelable: true,
    ...modifiers,
  });
  comboboxOf(field).dispatchEvent(event);
  await settle();
  return event;
}

/** Opens the field's option list the way a user does: a click on a select, Down in a combobox. */
export async function openOptionList(field: HTMLElement): Promise<void> {
  const combobox = comboboxOf(field);
  combobox.focus();
  if (combobox instanceof HTMLInputElement) {
    await pressKey(field, 'ArrowDown');
  } else {
    combobox.click();
    await settle();
  }
}

export function isOptionListOpen(field: HTMLElement): boolean {
  return listboxOf(field) !== null;
}

/** The visible text of every option of the open list, in order. */
export function optionLabels(field: HTMLElement): string[] {
  return Array.from(field.querySelectorAll('[role="option"]')).map((option) =>
    option.textContent.trim(),
  );
}

/** Clicks the option with this label in the open list. */
export async function chooseOption(field: HTMLElement, label: string): Promise<void> {
  const option = Array.from(field.querySelectorAll<HTMLElement>('[role="option"]')).find(
    (candidate) => candidate.textContent.trim() === label,
  );
  if (option === undefined) {
    throw new Error(`No option "${label}" in the open list.`);
  }
  option.click();
  await settle();
}

/** Opens the list, chooses the option with this label and waits for the list to close. */
export async function selectOption(field: HTMLElement, label: string): Promise<void> {
  await openOptionList(field);
  await chooseOption(field, label);
}
