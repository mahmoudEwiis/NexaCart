import { Directive, viewChild } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { CanLeave } from '../../../shared/forms/unsaved-changes.guard';

/** A page with one form that asks before its changes are lost. It needs a confirm dialog in its template. */
@Directive({ host: { '(window:beforeunload)': 'warnBeforeClosing($event)' } })
export abstract class SettingsPage implements CanLeave {
  protected abstract readonly form: FormGroup;
  private readonly confirmation = viewChild.required(ConfirmDialog);
  private saved: string | null = null;

  canLeave(): boolean | Promise<boolean> {
    return !this.hasChanges() || this.confirmation().ask();
  }

  protected warnBeforeClosing(event: BeforeUnloadEvent): void {
    if (this.hasChanges()) {
      event.preventDefault();
    }
  }

  /** What is in the form now is what the server has. */
  protected markSaved(): void {
    this.saved = JSON.stringify(this.form.getRawValue());
  }

  protected hasChanges(): boolean {
    return this.saved !== null && this.saved !== JSON.stringify(this.form.getRawValue());
  }
}
