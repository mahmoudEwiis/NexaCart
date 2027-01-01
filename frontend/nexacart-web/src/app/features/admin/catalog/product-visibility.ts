import { Injectable, inject, signal } from '@angular/core';
import { Subject, firstValueFrom } from 'rxjs';
import { errorKey } from '../../../core/api/models/api-error';
import { ProductAdminService } from '../../../core/catalog/product-admin.service';
import {
  Product,
  ProductFlags,
  ProductStatus,
  statusOf,
} from '../../../core/catalog/product.models';
import { LocalizedName, I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';

const SEVERITIES = { draft: 'secondary', published: 'success', archived: 'secondary' } as const;

export const statusKeyOf = (product: ProductFlags): `product.status.${ProductStatus}` =>
  `product.status.${statusOf(product)}`;
export const severityOf = (product: ProductFlags) => SEVERITIES[statusOf(product)];

/** Hides products from the store, or shows them. Nothing is asked, because it can be taken back. */
@Injectable({ providedIn: 'root' })
export class ProductVisibility {
  private readonly service = inject(ProductAdminService);
  private readonly toast = inject(ToastService);
  private readonly i18n = inject(I18nService);

  private readonly busy = signal(false);
  /** A product as it is now, also when it was taken back from another page. Null when something went wrong. */
  readonly changes = new Subject<Product | null>();

  async set(
    product: LocalizedName & { readonly id: string },
    isPublished: boolean,
    button: HTMLElement,
  ): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      const changed = await firstValueFrom(this.service.setPublished(product.id, isPublished));
      this.changes.next(changed);
      this.toast.success(
        changed.isPublished ? 'product.shown' : 'product.hidden',
        { name: this.i18n.nameOf(product) },
        {
          label: 'form.undo',
          run: () => {
            // The message goes away together with its button.
            button.focus();
            void this.set(product, !changed.isPublished, button);
          },
        },
      );
    } catch (error) {
      this.toast.error(errorKey(error));
      this.changes.next(null);
    } finally {
      this.busy.set(false);
    }
  }
}
