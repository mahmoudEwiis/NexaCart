import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
} from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ReturnRequest } from '../../../core/orders/return.models';

/** What a customer gives back, why, and what the store says. */
@Component({
  selector: 'app-return-lines',
  template: `
    @let shown = request();
    <ul>
      @for (item of shown.items; track item.id) {
        <li>
          <div>
            <p class="name">
              <bdi>{{ i18n.textOf(item.productName, item.productNameAr) }}</bdi>
            </p>
            @if (forEmployees()) {
              <p class="soft">
                <bdi>{{ item.sku }}</bdi>
              </p>
            }
            @if (item.variantDescription) {
              <p class="soft">
                <bdi>{{ i18n.textOf(item.variantDescription, item.variantDescriptionAr) }}</bdi>
              </p>
            }
            <p class="soft">{{ t('order.quantity', { count: item.quantity }) }}</p>
            @if (forEmployees() && item.restockedQuantity !== null) {
              <p class="soft">{{ t('returns.restocked', { count: item.restockedQuantity }) }}</p>
            }
          </div>
          <bdi>{{ i18n.formatPrice(item.value) }}</bdi>
        </li>
      }
    </ul>
    <p>
      <span class="soft">{{ t('field.returnReason') }}:</span>&ngsp;
      {{ t(reason()) }}
    </p>
    @if (shown.comment; as comment) {
      <p class="long">
        <bdi>{{ comment }}</bdi>
      </p>
    }
    @if (shown.answer; as answer) {
      <p class="long">
        <span class="soft">{{ t('return.answer') }}</span>&ngsp;
        <bdi>{{ answer }}</bdi>
      </p>
    }
    @if (shown.refundedAmount > 0) {
      <p>
        <span class="soft">{{ t('return.refunded') }}</span>&ngsp;
        <bdi class="name">{{ i18n.formatPrice(shown.refundedAmount) }}</bdi>
      </p>
    }
  `,
  styles: `
    :host {
      display: grid;
      gap: 0.75rem;
    }

    li {
      display: flex;
      justify-content: space-between;
      gap: 1rem;
      padding-block: 0.625rem;
      border-block-end: 1px solid var(--line);
    }

    div,
    .long {
      min-inline-size: 0;
      overflow-wrap: anywhere;
    }

    .long {
      white-space: pre-line;
    }

    .name {
      font-weight: 600;
    }

    .soft {
      color: var(--ink-soft);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnLines {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly request = input.required<ReturnRequest>();
  readonly forEmployees = input(false, { transform: booleanAttribute });
  protected readonly reason = computed(() => `return.reason.${this.request().reason}` as const);
}
