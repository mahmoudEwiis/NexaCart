import { InventoryItem, StockActivity } from '../../../../core/inventory/inventory.models';
import { stockDays } from './stock-days';

const item = (variantId: string, onHand: number) => ({ variantId, onHand }) as InventoryItem;
const items = [item('a', 7), item('b', 3)];
const activity: StockActivity = {
  // Summer time ends in between, which must not add or lose a day.
  from: '2026-10-28',
  to: '2026-10-31',
  changes: [
    { variantId: 'a', day: '2026-10-29', added: 10, removed: 1, shipped: 1 },
    { variantId: 'a', day: '2026-10-31', added: 0, removed: 2, shipped: 2 },
    { variantId: 'b', day: '2026-10-31', added: 3, removed: 0, shipped: 0 },
  ],
};

describe('stockDays', () => {
  it('works every day back from what is there now', () => {
    expect(stockDays(activity, items)).toEqual([
      { day: '2026-10-28', added: 0, removed: 0, onHand: 0 },
      { day: '2026-10-29', added: 10, removed: 1, onHand: 9 },
      { day: '2026-10-30', added: 0, removed: 0, onHand: 9 },
      { day: '2026-10-31', added: 3, removed: 2, onHand: 10 },
    ]);
  });

  it('can be of one variant only', () => {
    expect(stockDays(activity, items, 'b').map(({ onHand }) => onHand)).toEqual([0, 0, 0, 3]);
  });
});
