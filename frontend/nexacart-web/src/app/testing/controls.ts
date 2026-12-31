import { getDebugNode } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Select } from 'primeng/select';
import { ToastService } from '../core/toast/toast.service';

/**
 * The control with a name. Choices are not native ones, so a stand-in lets tests read and change them in the same way as
 * the other fields. The browser tests open and click the real list.
 */
export function controlOf<T extends HTMLElement = HTMLInputElement>(
  root: ParentNode,
  name: string,
): T | null {
  const element = root.querySelector<HTMLElement>(
    `:is(input, select, textarea, [role="combobox"])[name="${name}"]`,
  );
  return element?.role === 'combobox'
    ? (new SelectStandIn(element) as unknown as T)
    : (element as T | null);
}

class SelectStandIn {
  readonly tagName = 'SELECT';
  private readonly select: Select;

  constructor(private readonly element: HTMLElement) {
    this.select = getDebugNode(element.closest('p-select')!)!.componentInstance as Select;
  }

  get options(): { value: string; label: string }[] {
    return this.select.options as { value: string; label: string }[];
  }

  get value(): string {
    return this.select.modelValue() as string;
  }

  set value(value: string) {
    this.pick(this.options.findIndex((option) => option.value === value));
  }

  set selectedIndex(index: number) {
    this.pick(index);
  }

  /** Changing the value already told the form. */
  dispatchEvent(): void {
    this.element.dispatchEvent(new Event('blur'));
  }

  private pick(index: number): void {
    const option = this.options[index];
    if (!option) {
      throw new Error('There is no such choice.');
    }
    this.select.onOptionSelect(new Event('click'), option);
  }
}

/** What the toasts said, in a test without the component that shows them. */
export function shownToasts(): string[] {
  return (TestBed.inject(ToastService)['waiting'] ?? []).map(({ summary }) => summary ?? '');
}

/** Waits for the question before something that can't be undone, and gives it back. */
export function question(): Promise<HTMLElement> {
  return vi.waitFor(() => {
    const dialog = document.querySelector<HTMLElement>('.p-dialog[role="alertdialog"]');
    if (!dialog) {
      throw new Error('Nothing was asked.');
    }
    return dialog;
  });
}

/** Presses one of its two buttons. */
export async function answerQuestion(yes: boolean): Promise<void> {
  const dialog = await question();
  dialog
    .querySelector<HTMLElement>(`.p-confirmdialog-${yes ? 'accept' : 'reject'}-button`)!
    .click();
  await vi.waitFor(() =>
    expect(document.querySelector('.p-dialog[role="alertdialog"]')).toBeNull(),
  );
}
