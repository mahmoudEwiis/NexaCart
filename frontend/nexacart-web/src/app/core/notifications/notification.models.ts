export type NotificationType =
  | 'OrderConfirmed'
  | 'OrderProcessing'
  | 'OrderShipped'
  | 'OrderDelivered'
  | 'OrderCancelled'
  | 'OrderNotPaid'
  | 'OrderReturned';

/** Something that happened to an order of the customer. */
export interface Notification {
  /** Newer ones have a higher id. */
  readonly id: string;
  readonly type: NotificationType;
  readonly orderId: string;
  readonly orderNumber: string;
  readonly isRead: boolean;
  readonly createdAt: string;
}

export interface UnreadNotifications {
  readonly unreadCount: number;
}
