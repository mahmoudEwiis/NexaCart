import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Takes the place of content that couldn't be loaded. */
@Component({
  selector: 'app-load-error',
  imports: [ButtonDirective],
  template: `
    <p role="alert">{{ t(errorKey(error())) }}</p>
    <button pButton type="button" severity="secondary" (click)="retry.emit()">
      {{ t('app.retry') }}
    </button>
  `,
  styles: `
    :host {
      display: grid;
      justify-items: start;
      gap: 0.75rem;
    }

    p {
      color: var(--danger);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoadError {
  protected readonly t = inject(I18nService).t;
  protected readonly errorKey = errorKey;

  readonly error = input.required<unknown>();
  readonly retry = output();
}
