import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

const CONFIRMED = 'confirmed';

/** Asks before something that can't be undone. A modal dialog, so the browser handles focus and Escape. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [ButtonDirective],
  template: `
    <dialog #dialog aria-labelledby="confirm-heading">
      <form method="dialog">
        <h1 id="confirm-heading">{{ t(heading()) }}</h1>
        <ng-content />
        <div class="buttons">
          <button pButton severity="secondary" value="" autofocus>{{ t('form.cancel') }}</button>
          <button pButton severity="danger" value="${CONFIRMED}">{{ t(action()) }}</button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: './confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmDialog {
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly heading = input.required<TranslationKey>();
  /** Says what happens, such as "Delete", instead of "Yes". */
  readonly action = input.required<TranslationKey>();

  /** Resolves to false when the user cancels, in any way. */
  ask(): Promise<boolean> {
    const dialog = this.dialog().nativeElement;
    // Escape leaves the answer of the last time in place.
    dialog.returnValue = '';
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(dialog.returnValue === CONFIRMED), {
        once: true,
      }),
    );
  }
}
