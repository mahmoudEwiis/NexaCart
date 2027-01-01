import { OrderStatus } from '../../../core/orders/order.models';

interface Look {
  readonly icon: string;
  readonly severity: 'warn' | 'info' | 'success' | 'danger' | 'secondary';
}

/** The icon and color of every status, in the badge and in the progress. */
export const ORDER_LOOKS: Readonly<Record<OrderStatus, Look>> = {
  Pending: { icon: 'pi pi-clock', severity: 'warn' },
  Confirmed: { icon: 'pi pi-check', severity: 'info' },
  Processing: { icon: 'pi pi-box', severity: 'info' },
  Shipped: { icon: 'pi pi-truck', severity: 'info' },
  Delivered: { icon: 'pi pi-home', severity: 'success' },
  Cancelled: { icon: 'pi pi-times', severity: 'danger' },
  Returned: { icon: 'pi pi-undo', severity: 'secondary' },
};
