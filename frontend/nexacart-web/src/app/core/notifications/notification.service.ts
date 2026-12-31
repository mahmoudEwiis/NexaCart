import { DOCUMENT, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { Observable, filter, firstValueFrom, fromEvent, merge } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { SessionService } from '../auth/services/session.service';
import { Notification, UnreadNotifications } from './notification.models';

/** How old the count can get while somebody uses the store, in milliseconds. */
const MAX_AGE = 60_000;

/** What the signed-in user is told about their orders. Guests have nothing. */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);
  private readonly document = inject(DOCUMENT);

  private readonly userId = computed(() => this.session.user()?.id ?? null);
  private readonly count = signal(0);
  private askedAt = 0;
  /** Only the answer to the last question counts, because an older one can arrive later. */
  private question = 0;

  /** How many the user didn't see yet. */
  readonly unread = this.count.asReadonly();

  constructor() {
    effect(() => {
      this.userId();
      untracked(() => {
        this.count.set(0);
        void this.refresh();
      });
    });

    // Asks when somebody uses the store or comes back to it, so forgotten tabs don't keep the server busy.
    merge(
      inject(Router).events.pipe(filter((event) => event instanceof NavigationEnd)),
      fromEvent(this.document, 'visibilitychange'),
    )
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        if (this.document.visibilityState === 'visible' && Date.now() - this.askedAt > MAX_AGE) {
          void this.refresh();
        }
      });
  }

  /** The newest first. */
  find(page: number): Observable<PagedResult<Notification>> {
    return this.api.get(['notifications'], { page });
  }

  /** Marks this one and all older ones as read. */
  async readUntil(lastId: number): Promise<void> {
    await this.ask(this.api.post(['notifications', 'read'], { lastId }));
  }

  /** Marks what is about an order as read, because the customer looks at it. Never fails. */
  async readOrder(orderId: number): Promise<void> {
    try {
      await this.ask(this.api.post(['notifications', 'orders', orderId, 'read']));
    } catch {
      // They stay unread, and the page of the order works without it.
    }
  }

  /** Never fails. The last count stays. */
  private async refresh(): Promise<void> {
    if (this.userId() === null) {
      return;
    }
    this.askedAt = Date.now();
    try {
      await this.ask(this.api.get(['notifications', 'unread']));
    } catch {
      // The count is an extra on pages that work without it.
    }
  }

  private async ask(request: Observable<UnreadNotifications>): Promise<void> {
    const userId = this.userId();
    const question = ++this.question;
    const { unreadCount } = await firstValueFrom(request);
    if (question === this.question && this.userId() === userId) {
      this.count.set(unreadCount);
    }
  }
}
