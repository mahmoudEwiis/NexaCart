import { ChangeDetectionStrategy, Component, computed, inject, input, model } from '@angular/core';
import { StoreVariant, VariantAttribute } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { choicesOf, choose } from './variant-choices';

/** Chooses a variant by its values, such as a color and a size. */
@Component({
  selector: 'app-variant-picker',
  template: `
    @for (choice of choices(); track choice.attribute.attributeId) {
      <fieldset>
        <legend>
          <bdi>{{ i18n.nameOf(choice.attribute) }}</bdi>
        </legend>
        <div class="options">
          @for (option of choice.options; track option.value.value) {
            <label [class.other]="!option.fits" [class.sold-out]="option.soldOut">
              <input
                type="radio"
                name="attribute-{{ choice.attribute.attributeId }}"
                [value]="option.value.value"
                [checked]="option.selected"
                (change)="select(option.value)"
              />
              <bdi>{{ i18n.textOf(option.value.value, option.value.valueAr) }}</bdi>
              @if (!option.fits) {
                <span class="cdk-visually-hidden">({{ i18n.t('productPage.unavailable') }})</span>
              }
              @if (option.soldOut) {
                <span class="cdk-visually-hidden">({{ i18n.t('stock.out') }})</span>
              }
            </label>
          }
        </div>
      </fieldset>
    }
  `,
  styles: `
    :host {
      display: grid;
      gap: 1.25rem;
    }

    fieldset {
      min-inline-size: 0;
      margin: 0;
      padding: 0;
      border: 0;
    }

    legend {
      margin-block-end: 0.5rem;
      padding: 0;
      font-weight: 600;
    }

    .options {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    label {
      position: relative;
      display: grid;
      place-items: center;
      min-inline-size: 2.75rem;
      min-block-size: 2.75rem;
      padding: 0.375rem 1rem;
      border: 1px solid var(--line-strong);
      border-radius: var(--radius);
      background: var(--surface);
      overflow-wrap: anywhere;
      cursor: pointer;

      &:hover {
        border-color: var(--brand);
      }

      /* Can still be chosen: the other choices then move to what exists. */
      &.other {
        border-style: dashed;
        color: var(--ink-soft);
      }

      /* Can be chosen too, to see the price. */
      &.sold-out {
        color: var(--ink-soft);

        bdi {
          text-decoration: line-through;
        }
      }

      &:has(:checked) {
        border-color: var(--brand);
        outline: 2px solid var(--brand);
        outline-offset: -2px;
        background: var(--brand-soft);
        color: var(--brand-strong);
      }

      &:has(:focus-visible) {
        outline: 3px solid var(--brand);
        outline-offset: 2px;
      }
    }

    /* Covers its label, so touch and screen readers find it where it looks to be. */
    input {
      position: absolute;
      inset: 0;
      inline-size: 100%;
      block-size: 100%;
      margin: 0;
      opacity: 0;
      cursor: inherit;
    }

    @media (forced-colors: active) {
      label:has(:checked) {
        outline-color: Highlight;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VariantPicker {
  protected readonly i18n = inject(I18nService);

  readonly variants = input.required<readonly StoreVariant[]>();
  readonly selected = model.required<StoreVariant>();

  protected readonly choices = computed(() => choicesOf(this.variants(), this.selected()));

  protected select(value: VariantAttribute): void {
    this.selected.set(choose(this.variants(), this.selected(), value));
  }
}
