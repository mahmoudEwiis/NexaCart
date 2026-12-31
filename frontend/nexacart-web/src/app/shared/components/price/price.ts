import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Tag } from 'primeng/tag';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** A price, with what it was reduced from. */
@Component({
  selector: 'app-price',
  imports: [Tag],
  templateUrl: './price.html',
  styleUrl: './price.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Price {
  protected readonly i18n = inject(I18nService);

  readonly price = input.required<number>();
  readonly compareAt = input<number | null>(null);
  /** For a product whose other variants cost more. */
  readonly from = input(false);

  /** Cards show it on the picture instead. */
  readonly withSaving = input(true);

  protected readonly percent = computed(() => savingOf(this.price(), this.compareAt()));
}

/** In percent. Rounded down, so it never promises too much. */
export function savingOf(price: number, compareAt: number | null): number {
  return compareAt ? Math.max(0, Math.floor(((compareAt - price) / compareAt) * 100)) : 0;
}
