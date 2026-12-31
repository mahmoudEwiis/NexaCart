import { Cart } from '../cart/cart.models';
import { StoredImage } from '../catalog/catalog.models';

export type OrderStatus =
  'Pending' | 'Confirmed' | 'Processing' | 'Shipped' | 'Delivered' | 'Cancelled' | 'Returned';

export type PaymentMethod = 'CashOnDelivery' | 'Online';

export type PaymentStatus = 'Pending' | 'Paid' | 'Failed';

/** Pending while the payment provider didn't answer. */
export type RefundStatus = 'Pending' | 'Completed' | 'Failed';

export interface OrderPrice {
  readonly subtotal: number;
  /** What the coupon takes off the products. */
  readonly discountTotal: number;
  readonly shippingFee: number;
  /** Already in the grand total. */
  readonly taxTotal: number;
  readonly grandTotal: number;
}

/** What the customer would order now. */
export interface OrderPreview {
  readonly cart: Cart;
  /** Null when something in the cart can't be ordered as it is. */
  readonly price: OrderPrice | null;
  /** The ways to pay for this order. */
  readonly paymentMethods: readonly PaymentMethod[];
}

export interface OrderRequest {
  readonly addressId: number;
  readonly paymentMethod: PaymentMethod;
  /** The grand total on the screen. The server refuses the order when it isn't the total any more. */
  readonly expectedTotal: number;
}

export interface OrderSummary {
  readonly id: number;
  /** What people call the order, such as 270101-048213. */
  readonly number: string;
  readonly status: OrderStatus;
  readonly paymentMethod: PaymentMethod;
  /** The sum of the quantities. */
  readonly itemCount: number;
  readonly grandTotal: number;
  readonly createdAt: string;
}

/** The names and prices are those of the moment of the order. */
export interface OrderItem {
  readonly id: number;
  readonly variantId: number;
  readonly sku: string;
  readonly productName: string;
  readonly productNameAr: string | null;
  /** Such as "Color: Black, Size: M". */
  readonly variantDescription: string | null;
  readonly variantDescriptionAr: string | null;
  /** Null when the product can't be opened any more. */
  readonly slug: string | null;
  readonly image: StoredImage | null;
  readonly unitPrice: number;
  readonly quantity: number;
  readonly lineTotal: number;
  /** How many pieces the customer can ask to return now. */
  readonly returnableQuantity: number;
}

export interface OrderAddress {
  readonly recipientName: string;
  readonly phoneNumber: string;
  readonly governorateName: string;
  readonly governorateNameAr: string;
  readonly city: string;
  readonly street: string;
  readonly buildingNumber: string;
  readonly additionalDetails: string | null;
}

/** For a reason or a note. The same limit as OrderRules in the API. */
export const NOTE_MAX_LENGTH = 500;

/** Once the store accepted the order, unless nothing was sold in the end. */
export function hasInvoice({ status }: Pick<OrderSummary, 'status'>): boolean {
  return !(['Pending', 'Cancelled', 'Returned'] as OrderStatus[]).includes(status);
}

/** The governorate as other addresses have it. */
export function addressOf({ governorateName, governorateNameAr, ...rest }: OrderAddress) {
  return { ...rest, governorate: { name: governorateName, nameAr: governorateNameAr } };
}

export interface OrderShipment {
  readonly carrierName: string;
  /** Null when the carrier doesn't use one. */
  readonly trackingNumber: string | null;
}

export interface OrderStep {
  readonly status: OrderStatus;
  readonly createdAt: string;
}

export interface OrderRefund {
  readonly amount: number;
  readonly status: RefundStatus;
  readonly createdAt: string;
}

export interface Order extends Omit<OrderSummary, 'itemCount'>, OrderPrice {
  readonly items: readonly OrderItem[];
  readonly address: OrderAddress;
  readonly couponCode: string | null;
  /** The oldest step first. */
  readonly history: readonly OrderStep[];
  /** Null until the order is shipped. */
  readonly shipment: OrderShipment | null;
  /** Whether the customer can still cancel it. */
  readonly canCancel: boolean;
  /** Only while the order waits for an online payment. */
  readonly payBefore: string | null;
  /** How the latest online payment went. Null when nobody tried. */
  readonly onlinePayment: PaymentStatus | null;
  /** Null when nothing can be returned now. */
  readonly returnBefore: string | null;
  /** The oldest first. */
  readonly refunds: readonly OrderRefund[];
}
