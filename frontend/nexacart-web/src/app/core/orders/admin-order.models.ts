import {
  Order,
  OrderRefund,
  PaymentMethod,
  OrderShipment,
  OrderStatus,
  OrderSummary,
  PaymentStatus,
} from './order.models';

export const ORDER_STATUSES: readonly OrderStatus[] = [
  'Pending',
  'Confirmed',
  'Processing',
  'Shipped',
  'Delivered',
  'Cancelled',
  'Returned',
];

/** The same limits as OrderRules in the API. */
export const CARRIER_MAX_LENGTH = 100;
export const TRACKING_MAX_LENGTH = 100;

export interface AdminOrderFilter {
  /** A part of the order's number, or of a name, email or phone number. */
  readonly search?: string;
  /** Only the orders of one customer. */
  readonly customerId?: string;
  readonly status?: OrderStatus;
  readonly paymentMethod?: PaymentMethod;
  /** Only delivered orders whose cash the store doesn't have yet. */
  readonly cashDue?: boolean;
  /** Only orders whose customer should get money back. */
  readonly refundDue?: boolean;
  /** From this moment on. */
  readonly fromDate?: string;
  /** Up to, but not including, this moment. */
  readonly toDate?: string;
  readonly page: number;
}

/** The same filters as in the list, without what the counts are about. */
export type AdminOrderCountsFilter = Pick<
  AdminOrderFilter,
  'search' | 'paymentMethod' | 'fromDate' | 'toDate'
>;

/** How many orders wait for each step. */
export interface AdminOrderCounts {
  /** Without those that are paid online, which their payment confirms. */
  readonly toConfirm: number;
  readonly toPrepare: number;
  readonly toShip: number;
  readonly onTheWay: number;
  readonly cashDue: number;
  readonly refundDue: number;
}

/** With what employees need to move it on. */
export interface AdminOrderSummary extends OrderSummary {
  readonly isPaid: boolean;
  readonly customerId: string;
  readonly customerName: string;
  /** Of the recipient when the customer has none. */
  readonly phoneNumber: string;
  readonly shipment: OrderShipment | null;
  readonly nextStatuses: readonly OrderStatus[];
  readonly canCollectPayment: boolean;
  /** Goes back with every change, so nobody changes an order that they haven't seen. */
  readonly version: string;
  readonly governorateName: string;
  readonly governorateNameAr: string;
}

export interface AdminOrderStep {
  readonly status: OrderStatus;
  readonly note: string | null;
  /** Null when the system did it. */
  readonly userName: string | null;
  readonly createdAt: string;
}

export interface Refund extends OrderRefund {
  readonly id: string;
  readonly returnRequestId: string | null;
  readonly reason: string;
  /** Null when the system did it. */
  readonly userName: string | null;
}

export interface AdminPayment {
  readonly id: string;
  /** Cash is one too. */
  readonly provider: string;
  readonly status: PaymentStatus;
  readonly amount: number;
  /** What can still be given back. */
  readonly refundable: number;
  readonly refundDue: boolean;
  readonly paidAt: string | null;
  readonly refunds: readonly Refund[];
}

/** The payment that the money comes from, if there is anything left. */
export const refundablePayment = ({ payments }: AdminOrder): AdminPayment | undefined =>
  payments.find(({ status, refundable }) => status === 'Paid' && refundable > 0);

export interface RefundRequest {
  readonly amount: number;
  readonly reason: string;
  /** The return that the money is for. */
  readonly returnRequestId: string | null;
}

export interface AdminOrder {
  /** What the customer sees. */
  readonly order: Order;
  readonly customer: {
    readonly id: string;
    readonly fullName: string;
    readonly email: string | null;
    readonly phoneNumber: string | null;
  };
  /** The oldest step first. */
  readonly steps: readonly AdminOrderStep[];
  /** When the store got the money. */
  readonly paidAt: string | null;
  readonly nextStatuses: readonly OrderStatus[];
  readonly canCollectPayment: boolean;
  readonly payments: readonly AdminPayment[];
  /** Goes back with every change, so nobody changes an order that they haven't seen. */
  readonly version: string;
}

export interface StatusChange {
  readonly status: OrderStatus;
  /** Needed to cancel or return an order. */
  readonly note: string | null;
  /** Needed to ship an order. */
  readonly shipment: OrderShipment | null;
}
