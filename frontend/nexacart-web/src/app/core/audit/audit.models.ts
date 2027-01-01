/** A sensitive action that somebody did. */
export interface AuditEntry {
  readonly id: number;
  /** Such as "order.cash-collected". */
  readonly action: string;
  /** The kind of thing that changed, such as "Order". */
  readonly entityName: string;
  readonly entityId: string;
  /** Whose account changed. Null for everything that isn't an account. */
  readonly accountName: string | null;
  /** What changed. It is different for every action. */
  readonly details: unknown;
  /** Null when the system did it. */
  readonly userId: string | null;
  readonly userName: string | null;
  readonly createdAt: string;
}

export interface AuditFilter {
  /** Who did it. */
  readonly userId: string;
  readonly page: number;
}
