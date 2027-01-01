import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { SessionService } from '../auth/services/session.service';
import { StoreProductSummary } from '../catalog/store.models';

/** The products the signed-in user saved for later. Guests have none. */
@Injectable({ providedIn: 'root' })
export class WishlistService {
  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);

  private readonly userId = computed(() => this.session.user()?.id ?? null);
  private readonly ids = signal<ReadonlySet<string>>(new Set());
  private loading: Promise<void> = Promise.resolve();

  readonly count = computed(() => this.ids().size);

  constructor() {
    effect(() => {
      const userId = this.userId();
      untracked(() => {
        this.ids.set(new Set());
        this.loading = userId === null ? Promise.resolve() : this.load(userId);
      });
    });
  }

  has(productId: string): boolean {
    return this.ids().has(productId);
  }

  /** The last one saved first. */
  find(page: number): Observable<PagedResult<StoreProductSummary>> {
    return this.api.get(['wishlist'], { page });
  }

  /** Saves or removes a product. The change shows at once, and is taken back when it fails. */
  async set(productId: string, saved: boolean): Promise<void> {
    // The list that is on its way doesn't know about this change.
    await this.loading;
    const userId = this.userId();
    this.mark(productId, saved);
    try {
      await firstValueFrom(
        saved
          ? this.api.put(['wishlist', productId], null)
          : this.api.delete(['wishlist', productId]),
      );
    } catch (error) {
      if (this.userId() === userId) {
        this.mark(productId, !saved);
      }
      throw error;
    }
  }

  /** Never fails. Without the list nothing is marked, and saving a product again does no harm. */
  private async load(userId: number): Promise<void> {
    try {
      const ids = await firstValueFrom(this.api.get<readonly string[]>(['wishlist', 'ids']));
      if (this.userId() === userId) {
        this.ids.set(new Set(ids));
      }
    } catch {
      // The marks are an extra on pages that work without them.
    }
  }

  private mark(productId: string, saved: boolean): void {
    this.ids.update((ids) => {
      const changed = new Set(ids);
      if (saved) {
        changed.add(productId);
      } else {
        changed.delete(productId);
      }
      return changed;
    });
  }
}
