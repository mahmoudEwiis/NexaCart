import { InventoryItem, StockActivity } from '../../../../core/inventory/inventory.models';

/** One day of a product: what was added and removed, and what was left at the end of it. */
export interface StockLevel {
  readonly day: string;
  readonly added: number;
  readonly removed: number;
  readonly onHand: number;
}

const DAY = 24 * 60 * 60 * 1000;

/** Every day of the activity, the oldest first. The quantities are worked back from what is there now. */
export function stockDays(
  { from, to, changes }: StockActivity,
  items: readonly InventoryItem[],
  variantId?: string,
): StockLevel[] {
  const counts = (item: { readonly variantId: string }) =>
    !variantId || item.variantId === variantId;
  const ours = changes.filter(counts);
  let onHand = items.filter(counts).reduce((sum, item) => sum + item.onHand, 0);

  const days: StockLevel[] = [];
  for (let time = Date.parse(to); time >= Date.parse(from); time -= DAY) {
    const day = new Date(time).toISOString().slice(0, 10);
    const ofDay = ours.filter((change) => change.day === day);
    const added = ofDay.reduce((sum, change) => sum + change.added, 0);
    const removed = ofDay.reduce((sum, change) => sum + change.removed, 0);
    days.push({ day, added, removed, onHand });
    onHand += removed - added;
  }
  return days.reverse();
}
