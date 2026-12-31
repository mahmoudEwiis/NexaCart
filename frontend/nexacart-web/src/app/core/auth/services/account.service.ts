import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { ApiService } from '../../api/services/api.service';
import { I18nService } from '../../i18n/services/i18n.service';
import { Device, LinkToken, PasswordChange, Registration } from '../models/auth.models';

/** Creates accounts, proves who owns them through emailed links, and keeps them safe. */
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

  /** Signs the other devices out. */
  async changePassword(change: PasswordChange): Promise<void> {
    await this.post('change-password', change);
  }

  getDevices(): Observable<readonly Device[]> {
    return this.api.get(['auth', 'sessions']);
  }

  async signOutDevice(id: string | 'others'): Promise<void> {
    await firstValueFrom(this.api.delete(['auth', 'sessions', id]));
  }

  private post(action: string, body?: unknown): Promise<unknown> {
    return firstValueFrom(this.api.post(['auth', action], body));
  }
}
