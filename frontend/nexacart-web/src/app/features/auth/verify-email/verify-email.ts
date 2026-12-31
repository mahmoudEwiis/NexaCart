import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { AccountService } from '../../../core/auth/services/account.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { AuthPage } from '../auth-page/auth-page';
import { takeLinkToken } from '../link-token';

@Component({
  selector: 'app-verify-email',
  imports: [RouterLink, ButtonDirective, AuthPage],
  template: `
    <app-auth-page heading="auth.verify.title">
      @if (error(); as text) {
        <p class="alert" role="alert">{{ t(text) }}</p>
        <p>{{ t('auth.verify.help') }}</p>
      } @else {
        <p role="status">{{ t(done() ? 'auth.verify.done' : 'auth.verify.pending') }}</p>
      }
      <a pButton routerLink="/">{{ t('notFound.back') }}</a>
    </app-auth-page>
  `,
  styleUrl: '../auth-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VerifyEmail implements OnInit {
  private readonly account = inject(AccountService);
  private readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  private readonly link = takeLinkToken();
  protected readonly done = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  async ngOnInit(): Promise<void> {
    if (!this.link) {
      this.error.set('error.invalid_link');
      return;
    }

    try {
      await this.account.verifyEmail(this.link);
      this.done.set(true);
    } catch (error) {
      this.error.set(errorKey(error));
      return;
    }

    await this.session.restore();
    if (this.session.user()) {
      // Hides the reminder. It also goes away on the next visit, so a failure here doesn't matter.
      await this.session.reloadUser().catch(() => undefined);
    }
  }
}
