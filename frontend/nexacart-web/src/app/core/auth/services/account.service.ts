import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiService } from '../../api/services/api.service';
import { I18nService } from '../../i18n/services/i18n.service';
import { LinkToken, Registration } from '../models/auth.models';

/** Creates accounts, and proves who owns them through emailed links. */
@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly api = inject(ApiService);
  private readonly i18n = inject(I18nService);

  /** The emails to the new user will be in the current language. */
  async register(registration: Registration): Promise<void> {
    await this.post('register', { ...registration, language: this.i18n.language() });
  }

  async verifyEmail(link: LinkToken): Promise<void> {
    await this.post('verify-email', link);
  }

  async resendVerification(): Promise<void> {
    await this.post('resend-verification');
  }

  /** Succeeds for unknown emails too, to not reveal who has an account. */
  async forgotPassword(email: string): Promise<void> {
    await this.post('forgot-password', { email });
  }

  async resetPassword(link: LinkToken, newPassword: string): Promise<void> {
    await this.post('reset-password', { ...link, newPassword });
  }

  private post(action: string, body?: unknown): Promise<unknown> {
    return firstValueFrom(this.api.post(['auth', action], body));
  }
}
