import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** The frame of the account pages: a narrow card with a heading. */
@Component({
  selector: 'app-auth-page',
  template: `
    <h1>{{ t(heading()) }}</h1>
    @if (intro(); as text) {
      <p>{{ t(text) }}</p>
    }
    <ng-content />
  `,
  styleUrl: './auth-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuthPage {
  protected readonly t = inject(I18nService).t;

  readonly heading = input.required<TranslationKey>();
  readonly intro = input<TranslationKey>();
}
