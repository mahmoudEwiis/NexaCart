import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** The frame of the account pages: the form with a heading, and on wide screens what an account is good for. */
@Component({
  selector: 'app-auth-page',
  templateUrl: './auth-page.html',
  styleUrl: './auth-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AuthPage {
  protected readonly t = inject(I18nService).t;

  protected readonly reasons = [
    { icon: 'pi-truck', text: 'auth.side.orders' },
    { icon: 'pi-heart', text: 'auth.side.saved' },
    { icon: 'pi-credit-card', text: 'auth.side.pay' },
  ] as const;

  readonly heading = input.required<TranslationKey>();
  readonly intro = input<TranslationKey>();
}
