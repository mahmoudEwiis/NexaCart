import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService, Language } from '../../../core/i18n/services/i18n.service';
import { SelectField, SelectOption } from '../../../shared/components/select-field/select-field';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { localPhoneNumber, notEmpty, phoneNumber } from '../../../shared/forms/validators';
import { Message } from 'primeng/message';

@Component({
  selector: 'app-profile',
  imports: [ReactiveFormsModule, ButtonDirective, SelectField, TextField, Message],
  templateUrl: './profile.html',
  styleUrl: './profile.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Profile {
  private readonly session = inject(SessionService);
  protected readonly t = inject(I18nService).t;

  /** The guard of the account area makes sure that there is a user. */
  protected readonly user = this.session.user()!;

  protected readonly languages: readonly SelectOption[] = [
    { value: 'en', label: 'English' },
    { value: 'ar', label: 'العربية' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: [this.user.fullName, notEmpty],
    phoneNumber: [localPhoneNumber(this.user.phoneNumber), [notEmpty, phoneNumber]],
    language: [this.user.language as string],
  });

  protected readonly submission = formSubmission(
    this.form,
    () => {
      const { fullName, phoneNumber, language } = this.form.getRawValue();
      return this.session.updateProfile({ fullName, phoneNumber, language: language as Language });
    },
    'profile.saved',
  );
}
