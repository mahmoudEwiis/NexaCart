import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { ProductImage } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** One large image, and small ones to choose it with. */
@Component({
  selector: 'app-product-gallery',
  template: `
    <div class="main">
      @if (current(); as image) {
        <img [src]="image.image.url" [alt]="alt()" fetchpriority="high" />
      } @else {
        <i class="pi pi-image" aria-hidden="true"></i>
      }
    </div>
    @if (images().length > 1) {
      <ul [attr.aria-label]="t('productPage.images')">
        @for (image of images(); track image.id) {
          <li>
            <button
              type="button"
              [attr.aria-label]="
                t('productPage.showImage', { number: $index + 1, total: images().length })
              "
              [attr.aria-pressed]="image.id === current()?.id"
              (click)="chosen.set(image.id)"
            >
              <img [src]="image.image.smallUrl" alt="" />
            </button>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    :host {
      display: grid;
      align-content: start;
      gap: 0.75rem;
    }

    .main,
    button {
      display: grid;
      place-items: center;
      aspect-ratio: 1;
      overflow: hidden;
      border: 1px solid var(--line);
      border-radius: var(--radius);
      background: var(--surface);
    }

    .main {
      color: var(--line-strong);

      .pi {
        font-size: 4rem;
      }
    }

    img {
      inline-size: 100%;
      block-size: 100%;
      min-block-size: 0;
      object-fit: contain;
    }

    ul {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    button {
      inline-size: 4.25rem;
      padding: 0;
      cursor: pointer;

      &:hover {
        border-color: var(--brand);
      }

      &[aria-pressed='true'] {
        border-color: var(--brand);
        box-shadow: inset 0 0 0 2px var(--brand);

        img {
          padding: 3px;
        }
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductGallery {
  protected readonly t = inject(I18nService).t;

  readonly images = input.required<readonly ProductImage[]>();
  readonly alt = input.required<string>();

  protected readonly chosen = linkedSignal(
    () => (this.images().find((image) => image.isPrimary) ?? this.images()[0])?.id,
  );
  protected readonly current = computed(() =>
    this.images().find((image) => image.id === this.chosen()),
  );
}
