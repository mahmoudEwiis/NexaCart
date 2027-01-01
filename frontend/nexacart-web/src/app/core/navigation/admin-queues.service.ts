import { DOCUMENT, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, firstValueFrom, fromEvent, merge } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiPath, ApiQuery, ApiService } from '../api/services/api.service';
import { SessionService } from '../auth/services/session.service';
import { ADMIN_NAVIGATION, AdminQueue } from './admin-navigation';

/** How old the counts can get while somebody works, in milliseconds. */
const MAX_AGE = 30_000;

/** The lists that hold what waits. Only their length is used. */
const LISTS: Readonly<Record<AdminQueue, { readonly path: ApiPath; readonly query?: ApiQuery }>> = {
  inventory: { path: ['admin', 'inventory', 'low-stock'] },
  // Payments confirm the orders that are paid online.
  orders: {
    path: ['admin', 'orders'],
    query: { status: 'Pending', paymentMethod: 'CashOnDelivery' },
  },
  returns: { path: ['admin', 'returns'], query: { status: 'Requested' } },
  reviews: { path: ['admin', 'reviews'], query: { status: 'Pending' } },
};

export type QueueCounts = Readonly<Partial<Record<AdminQueue, number>>>;

/** How much waits for the staff, for the menu. Lives as long as the layout that provides it. */
@Injectable()
export class AdminQueuesService {
  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);
  private readonly document = inject(DOCUMENT);

  private readonly current = signal<QueueCounts>({});
  private askedAt = 0;

  /** Empty for the lists that the employee may not see. */
  readonly counts = this.current.asReadonly();

  constructor() {
    this.refresh();

    // Asks when somebody works or comes back, so forgotten tabs don't keep the server busy.
    merge(
      inject(Router).events.pipe(filter((event) => event instanceof NavigationEnd)),
      fromEvent(this.document, 'visibilitychange'),
    )
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        if (this.document.visibilityState === 'visible' && Date.now() - this.askedAt > MAX_AGE) {
          this.refresh();
        }
      });
  }

  private refresh(): void {
    this.askedAt = Date.now();
    for (const { queue, permissions } of ADMIN_NAVIGATION.flatMap((group) => group.items)) {
      if (queue && this.session.can(...permissions)) {
        void this.count(queue);
      }
    }
  }

  /** Never fails. The last count stays. */
  private async count(queue: AdminQueue): Promise<void> {
    const { path, query } = LISTS[queue];
    try {
      const { totalCount } = await firstValueFrom(
        this.api.get<PagedResult<unknown>>(path, { ...query, pageSize: 1 }),
      );
      this.current.update((counts) => ({ ...counts, [queue]: totalCount }));
    } catch {
      // The counts are an extra on a menu that works without them.
    }
  }
}
