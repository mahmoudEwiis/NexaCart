import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { AccountService } from '../../../core/auth/services/account.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { formSubmission } from '../../../shared/forms/form-submission';
import { newPassword } from '../../../shared/forms/validators';
import { AuthPage } from '../auth-page/auth-page';
import { takeLinkToken } from '../link-token';
import { PasswordField } from '../../../shared/components/password-field/password-field';
import { Message } from 'primeng/message';

@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink, ButtonDirective, AuthPage, PasswordField, Message],
  templateUrl: './reset-password.html',
  styleUrl: './reset-password.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResetPassword {
  private readonly account = inject(AccountService);
  private readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  protected readonly link = takeLinkToken();
  protected readonly done = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    newPassword: ['', newPassword],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    await this.account.resetPassword(this.link!, this.form.getRawValue().newPassword);
    this.done.set(true);
    // The server ended every session of the account.
    await this.session.restore();
    this.session.end();
  });
}
