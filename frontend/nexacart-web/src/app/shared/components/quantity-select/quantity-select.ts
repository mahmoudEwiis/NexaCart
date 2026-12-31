import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** How many to buy. Only offers what can be ordered. */
@Component({
  selector: 'app-quantity-select',
  template: `
    <label>
      <span>{{ t('field.quantity') }}</span>
      <select
        #select
        name="quantity"
        [attr.aria-describedby]="describedBy()"
        (change)="quantityChange.emit(+select.value)"
      >
        @for (option of options(); track option) {
          <option
            [value]="option"
            [selected]="option === quantity()"
            [disabled]="option > max() && option !== quantity()"
          >
            {{ option }}
          </option>
        }
      </select>
    </label>
  `,
  styles: `
    label {
      display: inline-flex;
      align-items: center;
      gap: 0.625rem;
    }

    select {
      min-block-size: 2.75rem;
      padding-inline: 0.75rem;
      border: 1px solid var(--line-strong);
      border-radius: var(--radius);
      background: var(--surface);
      color: inherit;
      /* Below 16 pixels, iPhones zoom in on the focused field. */
      font: inherit;
      cursor: pointer;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QuantitySelect {
  protected readonly t = inject(I18nService).t;
  private readonly select = viewChild.required<ElementRef<HTMLSelectElement>>('select');

  readonly quantity = input.required<number>();
  readonly max = input.required<number>();
  /** The id of what is being bought. */
  readonly describedBy = input<string>();
  readonly quantityChange = output<number>();

  protected readonly options = computed(() => {
    const options = Array.from({ length: this.max() }, (_, index) => index + 1);
    // There may be fewer left than what is in the cart.
    return this.quantity() > this.max() ? [...options, this.quantity()] : options;
  });

  /** Shows the quantity again after a choice that couldn't be saved. */
  reset(): void {
    this.select().nativeElement.value = String(this.quantity());
  }
}
