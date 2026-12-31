import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { ApiError } from '../../../core/api/models/api-error';
import { safeReturnUrl } from '../../../core/auth/return-url';
import { AccountService } from '../../../core/auth/services/account.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { email, newPassword, notEmpty, phoneNumber } from '../../../shared/forms/validators';
import { AuthPage } from '../auth-page/auth-page';

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink, ButtonDirective, AuthPage, TextField],
  templateUrl: './register.html',
  styleUrl: '../auth-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Register {
  private readonly account = inject(AccountService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  protected readonly t = inject(I18nService).t;

  readonly returnUrl = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', notEmpty],
    email: ['', [notEmpty, email]],
    phoneNumber: ['', [notEmpty, phoneNumber]],
    password: ['', newPassword],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    const registration = this.form.getRawValue();
    try {
      await this.account.register(registration);
    } catch (error) {
      // The server says it for the whole request, but it is about one field.
      throw error instanceof ApiError && error.code === 'email_taken'
        ? new ApiError(error.status, error.code, [
            { field: 'email', code: error.code, message: error.message },
          ])
        : error;
    }

    try {
      await this.session.login(registration);
      await this.router.navigateByUrl(safeReturnUrl(this.returnUrl()) ?? '/');
    } catch {
      // The account exists by now, so sending this form again would only fail.
      await this.router.navigate(['/login'], { queryParamsHandling: 'preserve' });
    }
  });
}
