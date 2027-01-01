import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { safeReturnUrl } from '../../../core/auth/return-url';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { email, notEmpty } from '../../../shared/forms/validators';
import { AuthPage } from '../auth-page/auth-page';
import { PasswordField } from '../../../shared/components/password-field/password-field';
import { Message } from 'primeng/message';

@Component({
  selector: 'app-login',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    AuthPage,
    TextField,
    PasswordField,
    Message,
  ],
  templateUrl: './login.html',
  styleUrl: './login.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Login {
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  protected readonly t = inject(I18nService).t;

  /** The page that asked the user to sign in. */
  readonly returnUrl = input<string>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [notEmpty, email]],
    password: ['', notEmpty],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    await this.session.login(this.form.getRawValue());
    const home = this.session.can('dashboard.read') ? '/admin' : '/';
    await this.router.navigateByUrl(safeReturnUrl(this.returnUrl()) ?? home);
  });
}
