import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

@Component({
  selector: 'app-coming-soon',
  template: `
    <h1>{{ t(heading()) }}</h1>
    <p>{{ t('comingSoon.text') }}</p>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ComingSoon {
  protected readonly t = inject(I18nService).t;

  /** Comes from the route's data. */
  readonly heading = input.required<TranslationKey>();
}
