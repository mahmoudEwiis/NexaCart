import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { Observable, firstValueFrom, map } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { SessionService } from '../auth/services/session.service';
import { Cart, CartMergeChange, CartMergeResult } from './cart.models';

const EMPTY: Cart = { items: [], itemCount: 0, subtotal: 0, canCheckout: false };

/**
 * The cart of the visitor, shared by the header and the pages. The server keeps it: for customers with their account,
 * and for guests with a cookie that scripts can't see.
 */
@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly api = inject(ApiService);
  private readonly session = inject(SessionService);

  private readonly userId = computed(() => this.session.user()?.id ?? null);
  private readonly current = signal<Cart | null>(null);
  private readonly failure = signal<unknown>(null);
  private readonly changes = signal<readonly CartMergeChange[]>([]);
  private last: Promise<unknown> = Promise.resolve();

  /** Null until it is loaded. */
  readonly cart = this.current.asReadonly();
  /** Why it couldn't be loaded, or null. */
  readonly error = this.failure.asReadonly();
  readonly itemCount = computed(() => this.current()?.itemCount ?? 0);
  /** What didn't fit when the guest's cart was added to the customer's. */
  readonly mergeChanges = this.changes.asReadonly();

  constructor() {
    // Signing in or out changes whose cart it is.
    effect(() => {
      this.userId();
      untracked(() => {
        this.current.set(null);
        this.changes.set([]);
        void this.reload();
      });
    });
  }

  /** Gets today's prices and stock. Never fails: see error. */
  reload(): Promise<void> {
    const userId = this.userId();
    return this.inTurn(async () => {
      // Somebody signed in or out in the meantime, so another load is on its way.
      if (this.userId() !== userId) {
        return;
      }

      try {
        const { cart, changes } = await firstValueFrom(this.request(userId));
        if (this.userId() === userId) {
          this.current.set(cart);
          this.failure.set(null);
          this.changes.update((earlier) => (changes.length > 0 ? changes : earlier));
        }
      } catch (error) {
        this.failure.set(error);
      }
    });
  }

  add(variantId: number, quantity: number): Promise<void> {
    return this.change(this.api.post<Cart>(['cart', 'items'], { variantId, quantity }));
  }

  setQuantity(itemId: number, quantity: number): Promise<void> {
    return this.change(this.api.put<Cart>(['cart', 'items', itemId], { quantity }));
  }

  remove(itemId: number): Promise<void> {
    return this.change(this.api.delete<Cart>(['cart', 'items', itemId]));
  }

  clear(): Promise<void> {
    return this.change(this.api.delete(['cart']).pipe(map(() => EMPTY)));
  }

  dismissMergeChanges(): void {
    this.changes.set([]);
  }

  /**
   * The first request after signing in brings the guest's cart along. Nobody here can tell whether there is one, and
   * without one the server just returns the customer's cart.
   */
  private request(userId: number | null): Observable<CartMergeResult> {
    return userId !== null && this.current() === null
      ? this.api.post<CartMergeResult>(['cart', 'merge'])
      : this.api.get<Cart>(['cart']).pipe(map((cart) => ({ cart, changes: [] })));
  }

  private change(request: Observable<Cart>): Promise<void> {
    return this.inTurn(async () => {
      const userId = this.userId();
      const cart = await firstValueFrom(request);
      if (this.userId() === userId) {
        this.current.set(cart);
        this.failure.set(null);
      }
    });
  }

  /**
   * One request after the other, so an old answer never replaces a newer one, and a guest's first two items don't
   * end up in two carts. Waits for the session, or a customer's item would go to a guest's cart.
   */
  private inTurn(work: () => Promise<void>): Promise<void> {
    const result = this.last.then(() => this.session.restore()).then(work);
    this.last = result.catch(() => undefined);
    return result;
  }
}
