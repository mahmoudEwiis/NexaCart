import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Says that there is nothing here yet. What to do about it goes inside. */
@Component({
  selector: 'app-empty-state',
  templateUrl: './empty-state.html',
  styleUrl: './empty-state.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmptyState {
  protected readonly t = inject(I18nService).t;

  readonly icon = input.required<string>();
  readonly text = input.required<TranslationKey>();
}
