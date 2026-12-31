import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** A price, with what it was reduced from. */
@Component({
  selector: 'app-price',
  template: `
    <span class="now">
      @if (from()) {
        {{ i18n.t('price.from') }}&ngsp;
      } @else if (compareAt()) {
        <span class="cdk-visually-hidden">{{ i18n.t('price.now') }}</span>&ngsp;
      }
      <bdi>{{ i18n.formatPrice(price()) }}</bdi> </span
    >&ngsp;
    @if (compareAt(); as old) {
      <span class="old">
        <span class="cdk-visually-hidden">{{ i18n.t('price.old') }}</span>&ngsp;
        <s
          ><bdi>{{ i18n.formatPrice(old) }}</bdi></s
        > </span
      >&ngsp;
      @if (percent() > 0) {
        <span class="saving">{{ i18n.t('price.saving', { percent: percent() }) }}</span>
      }
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: baseline;
      gap: 0.125rem 0.625rem;
    }

    .now {
      font-weight: 600;
    }

    .old {
      color: var(--ink-soft);
      font-size: 0.875em;
    }

    .saving {
      padding-inline: 0.5rem;
      border-radius: 1rem;
      background: var(--accent);
      color: var(--ink);
      font-size: max(0.75em, 0.8125rem);
      font-weight: 500;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Price {
  protected readonly i18n = inject(I18nService);

  readonly price = input.required<number>();
  readonly compareAt = input<number | null>(null);
  /** For a product whose other variants cost more. */
  readonly from = input(false);

  /** Rounded down, so it never promises too much. */
  protected readonly percent = computed(() => {
    const old = this.compareAt();
    return old ? Math.floor(((old - this.price()) / old) * 100) : 0;
  });
}
