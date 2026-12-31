import { Location } from '@angular/common';
import { DOCUMENT, DestroyRef, Injectable, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../api/models/api-error';
import { ApiService } from '../../api/services/api.service';
import {
  Credentials,
  LoginResponse,
  Permission,
  ProfileChanges,
  User,
} from '../models/auth.models';

/**
 * Holds the id of the signed-in user. Scripts can't see the refresh token's cookie, so this says whether it is worth
 * asking for a session, and tells the other tabs when somebody signs in or out.
 */
const STORAGE_KEY = 'signed-in-user';

/** In milliseconds. Long enough for the browser to store the cookie that another request received. */
const RETRY_DELAY = 500;

/**
 * Who is signed in. The access token is only kept in memory, so it is lost on reload and asked for again with the
 * refresh token, which is in a cookie that scripts can't read.
 */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly window = inject(DOCUMENT).defaultView;

  private readonly currentUser = signal<User | null>(null);
  private token: string | null = null;
  private restoration: Promise<void> | null = null;
  private renewal: Promise<boolean> | null = null;

  /** Null for guests, and until the session of an earlier visit is restored. */
  readonly user = this.currentUser.asReadonly();

  constructor() {
    const follow = (event: StorageEvent) => {
      if (event.key === STORAGE_KEY) {
        void this.followOtherTab(event.newValue);
      }
    };
    this.window?.addEventListener('storage', follow);
    inject(DestroyRef).onDestroy(() => this.window?.removeEventListener('storage', follow));
  }

  get accessToken(): string | null {
    return this.token;
  }

  /** True when the user has at least one of the permissions. */
  can(...permissions: readonly Permission[]): boolean {
    const granted = this.currentUser()?.permissions ?? [];
    return permissions.some((permission) => granted.includes(permission));
  }

  /** Continues the session of an earlier visit, once. Never fails: without a session the user is a guest. */
  restore(): Promise<void> {
    return (this.restoration ??= this.continueEarlierSession());
  }

  async login(credentials: Credentials): Promise<void> {
    this.start(await firstValueFrom(this.api.post<LoginResponse>(['auth', 'login'], credentials)));
  }

  async logout(): Promise<void> {
    try {
      // A renewal that ends after this one would sign the user in again.
      await this.renewal;
      await firstValueFrom(this.api.post(['auth', 'logout']));
    } catch {
      // The server can't be reached. Forgetting the session here is still what the user asked for.
    }
    this.end();
  }

  /**
   * Gets a new access token. Returns false when the session is over, and fails when the server can't be reached.
   * Requests that need it at the same moment share one call, because every refresh token works once.
   */
  renew(): Promise<boolean> {
    return (this.renewal ??= this.requestRenewal().finally(() => (this.renewal = null)));
  }

  /** Reads the user again after something about the account changed. */
  async reloadUser(): Promise<void> {
    this.currentUser.set(await firstValueFrom(this.api.get<User>(['auth', 'me'])));
  }

  async updateProfile(changes: ProfileChanges): Promise<void> {
    this.currentUser.set(await firstValueFrom(this.api.put<User>(['auth', 'me'], changes)));
  }

  /** Forgets the session, and leaves the page when it needs one. */
  end(): void {
    const wasSignedIn = this.currentUser() !== null;
    this.token = null;
    this.currentUser.set(null);
    writeStorage(null);

    if (wasSignedIn) {
      // Runs the guards of the current page again. Unlike router.url, this never has the token of an emailed link.
      void this.router.navigateByUrl(this.location.path() || '/', {
        onSameUrlNavigation: 'reload',
      });
    }
  }

  private start({ accessToken, user }: LoginResponse): void {
    this.token = accessToken;
    this.currentUser.set(user);
    writeStorage(user.id);
  }

  private async continueEarlierSession(): Promise<void> {
    if (readStorage() === null) {
      return;
    }

    try {
      await this.renew();
    } catch {
      // The server can't be reached. The next visit tries again.
    }
  }

  private async requestRenewal(): Promise<boolean> {
    try {
      this.start(await this.inTurn(() => this.requestToken()));
      return true;
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        this.end();
        return false;
      }
      throw error;
    }
  }

  private async requestToken(): Promise<LoginResponse> {
    const request = () => firstValueFrom(this.api.post<LoginResponse>(['auth', 'refresh-token']));
    try {
      return await request();
    } catch (error) {
      if (error instanceof ApiError && error.code === 'refresh_in_progress') {
        await new Promise((resolve) => setTimeout(resolve, RETRY_DELAY));
        return await request();
      }
      throw error;
    }
  }

  /** All tabs share the cookie, so they renew one after the other. */
  private inTurn<T>(work: () => Promise<T>): Promise<T> {
    const locks = this.window?.navigator.locks;
    return locks ? (locks.request('session-renewal', work) as Promise<T>) : work();
  }

  private async followOtherTab(userId: string | null): Promise<void> {
    if (userId === null) {
      this.end();
    } else if (userId !== String(this.currentUser()?.id)) {
      // Somebody else signed in, so what this tab shows isn't theirs.
      this.window?.location.reload();
    }
  }
}

function readStorage(): string | null {
  try {
    return localStorage.getItem(STORAGE_KEY);
  } catch {
    // Storage is blocked, so there may be a session. Any value makes us ask.
    return 'unknown';
  }
}

function writeStorage(userId: number | null): void {
  try {
    if (userId === null) {
      localStorage.removeItem(STORAGE_KEY);
    } else {
      localStorage.setItem(STORAGE_KEY, String(userId));
    }
  } catch {
    // Storage is blocked: other tabs find out on their next request.
  }
}
