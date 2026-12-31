import { Governorate } from '../shipping/address.models';

/** The rules of the store that employees can change. */
export interface StoreSettings {
  /** In percent. Prices include the tax. */
  readonly taxRate: number;
  /** Orders of at least this amount are delivered for free. Null without such an offer. */
  readonly freeShippingThreshold: number | null;
  /** How long an order waits for its online payment. */
  readonly paymentWindowMinutes: number;
  /** How long after the delivery customers can ask to return something. */
  readonly returnWindowDays: number;
}

export interface ShippingRate {
  readonly governorate: Governorate;
  /** Null when the store doesn't deliver there. */
  readonly price: number | null;
}

export interface ShippingRateChange {
  readonly governorateId: number;
  readonly price: number | null;
}
