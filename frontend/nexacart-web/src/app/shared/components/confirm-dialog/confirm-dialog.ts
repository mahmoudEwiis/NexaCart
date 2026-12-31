import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
} from '@angular/core';
import { ConfirmationService } from 'primeng/api';
import { ConfirmDialog as PrimeConfirmDialog } from 'primeng/confirmdialog';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Asks before something that can't be undone. */
@Component({
  selector: 'app-confirm-dialog',
  imports: [PrimeConfirmDialog],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.scss',
  // Its own, so a page can have several of these.
  providers: [ConfirmationService],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmDialog {
  private readonly confirmation = inject(ConfirmationService);
  private readonly document = inject(DOCUMENT);
  private readonly t = inject(I18nService).t;

  readonly heading = input.required<TranslationKey>();
  /** Says what happens, such as "Delete", instead of "Yes". */
  readonly action = input.required<TranslationKey>();
  readonly icon = input('pi-trash');

  /** Without this, the cross has no name for screen readers. */
  protected readonly attributes = computed(() => ({
    pcCloseButton: { root: { 'aria-label': this.t('form.close') } },
  }));

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    // PrimeNG also leaves the role on an empty element, where screen readers would find a dialog without a name.
    afterNextRender(() => host.querySelector('p-dialog')?.removeAttribute('role'));
  }

  /** Resolves to false when the user cancels, in any way. */
  ask(): Promise<boolean> {
    const opener = this.document.activeElement as HTMLElement | null;
    return new Promise((resolve) => {
      const answer = (value: boolean) => {
        // PrimeNG leaves the focus in the dialog that is gone.
        opener?.focus();
        resolve(value);
      };
      this.confirmation.confirm({
        header: this.t(this.heading()),
        closeOnEscape: true,
        rejectButtonProps: { label: this.t('form.cancel'), severity: 'secondary' },
        acceptButtonProps: { label: this.t(this.action()), severity: 'danger' },
        accept: () => answer(true),
        reject: () => answer(false),
      });
    });
  }
}
