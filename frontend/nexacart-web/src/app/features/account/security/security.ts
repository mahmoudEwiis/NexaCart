import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { deviceName } from '../../../core/auth/device-name';
import { AccountService } from '../../../core/auth/services/account.service';
import { SessionService } from '../../../core/auth/services/session.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { asFieldError, formSubmission } from '../../../shared/forms/form-submission';
import { newPassword, notEmpty } from '../../../shared/forms/validators';
import { PasswordField } from '../../../shared/components/password-field/password-field';
import { Message } from 'primeng/message';
import { Tag } from 'primeng/tag';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';

@Component({
  selector: 'app-security',
  imports: [
    ReactiveFormsModule,
    ButtonDirective,
    LoadError,
    PasswordField,
    Message,
    Tag,
    ListSkeleton,
  ],
  templateUrl: './security.html',
  styleUrl: './security.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Security {
  private readonly account = inject(AccountService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly user = inject(SessionService).user()!;
  protected readonly deviceName = deviceName;

  protected readonly form = inject(NonNullableFormBuilder).group({
    currentPassword: ['', notEmpty],
    newPassword: ['', newPassword],
  });

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      try {
        await this.account.changePassword(this.form.getRawValue());
      } catch (error) {
        throw asFieldError(error, { wrong_password: 'currentPassword' });
      }
      this.form.reset();
      // Changing the password signed them out.
      this.devices.reload();
    },
    'security.changed',
  );

  protected readonly devices = rxResource({ stream: () => this.account.getDevices() });
  protected readonly signingOut = signal(false);
  protected readonly signOutError = signal<TranslationKey | null>(null);

  protected iconOf(userAgent: string | null): string {
    return /Android|iPhone|iPad/.test(userAgent ?? '') ? 'pi-mobile' : 'pi-desktop';
  }

  /** Without an id, signs every other device out. */
  protected async signOut(id?: string): Promise<void> {
    this.signingOut.set(true);
    this.signOutError.set(null);
    try {
      await this.account.signOutDevice(id ?? 'others');
    } catch (error) {
      this.signOutError.set(errorKey(error));
    } finally {
      this.signingOut.set(false);
      this.devices.reload();
    }
  }
}
