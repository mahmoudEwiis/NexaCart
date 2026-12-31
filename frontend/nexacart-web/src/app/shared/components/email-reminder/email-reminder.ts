import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { errorKey } from '../../../core/api/models/api-error';
import { AccountService } from '../../../core/auth/services/account.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Asks signed-in users to confirm their email until they do. */
@Component({
  selector: 'app-email-reminder',
  template: `
    @if (visible()) {
      <aside class="bar">
        <p>{{ t('auth.reminder.text', { email: session.user()!.email }) }}</p>
        @if (result() !== 'auth.reminder.sent') {
          <button type="button" (click)="resend()">{{ t('auth.reminder.resend') }}</button>
        }
        <p role="status">{{ result() ? t(result()!) : '' }}</p>
      </aside>
    }
  `,
  styleUrl: './email-reminder.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmailReminder {
  private readonly account = inject(AccountService);
  protected readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  protected readonly visible = computed(() => this.session.user()?.emailConfirmed === false);
  protected readonly result = signal<TranslationKey | null>(null);

  protected async resend(): Promise<void> {
    try {
      await this.account.resendVerification();
      this.result.set('auth.reminder.sent');
    } catch (error) {
      this.result.set(errorKey(error));
    }
  }
}
