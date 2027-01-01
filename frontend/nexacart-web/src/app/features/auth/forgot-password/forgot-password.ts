import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { AccountService } from '../../../core/auth/services/account.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { email, notEmpty } from '../../../shared/forms/validators';
import { AuthPage } from '../auth-page/auth-page';
import { Message } from 'primeng/message';

@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink, ButtonDirective, AuthPage, TextField, Message],
  templateUrl: './forgot-password.html',
  styleUrl: './forgot-password.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ForgotPassword {
  private readonly account = inject(AccountService);
  protected readonly t = inject(I18nService).t;

  protected readonly sent = signal(false);
  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [notEmpty, email]],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.sent.set(false);
    await this.account.forgotPassword(this.form.getRawValue().email);
    this.sent.set(true);
  });
}
