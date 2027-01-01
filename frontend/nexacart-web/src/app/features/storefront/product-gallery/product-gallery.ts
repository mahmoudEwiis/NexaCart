import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { GalleriaModule } from 'primeng/galleria';
import { ProductImage } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/**
 * One large image, and small ones to choose it with. The small ones aren't those of PrimeNG: it writes a style sheet for
 * them as HTML, which the security policy of the store forbids, and a keyboard or a screen reader can't use them well.
 */
@Component({
  selector: 'app-product-gallery',
  imports: [GalleriaModule],
  templateUrl: './product-gallery.html',
  styleUrl: './product-gallery.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductGallery {
  protected readonly t = inject(I18nService).t;

  readonly images = input.required<readonly ProductImage[]>();
  readonly alt = input.required<string>();

  /** PrimeNG asks for a list that may change. */
  protected readonly slides = computed(() => [...this.images()]);
  protected readonly index = linkedSignal(() =>
    Math.max(
      0,
      this.images().findIndex((image) => image.isPrimary),
    ),
  );
  /** PrimeNG calls these buttons navigation, and gives them no name. */
  protected readonly attributes = computed(() => ({
    prevButton: { role: 'button', 'aria-label': this.t('productPage.previousImage') },
    nextButton: { role: 'button', 'aria-label': this.t('productPage.nextImage') },
  }));
}
