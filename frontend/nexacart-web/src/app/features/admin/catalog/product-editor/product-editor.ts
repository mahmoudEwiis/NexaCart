import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Message } from 'primeng/message';
import { forkJoin, of } from 'rxjs';
import { SessionService } from '../../../../core/auth/services/session.service';
import { AttributeAdminService } from '../../../../core/catalog/attribute-admin.service';
import { BrandAdminService } from '../../../../core/catalog/brand-admin.service';
import { CategoryAdminService } from '../../../../core/catalog/category-admin.service';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import { Product } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { CanLeave } from '../../../../shared/forms/unsaved-changes.guard';
import { ProductForm } from '../product-form/product-form';
import { ProductImages } from '../product-images/product-images';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Adds a product or changes one. Images come after adding it, because they belong to a saved product. */
@Component({
  selector: 'app-product-editor',
  imports: [
    RouterLink,
    ConfirmDialog,
    LoadError,
    Message,
    ProductForm,
    ProductImages,
    PageSkeleton,
  ],
  templateUrl: './product-editor.html',
  styleUrl: './product-editor.scss',
  host: { '(window:beforeunload)': 'warnBeforeClosing($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductEditor implements CanLeave {
  private readonly service = inject(ProductAdminService);
  private readonly brands = inject(BrandAdminService);
  private readonly categories = inject(CategoryAdminService);
  private readonly attributes = inject(AttributeAdminService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly form = viewChild(ProductForm);
  private readonly confirmation = viewChild.required(ConfirmDialog);

  /** From the route. Missing for a new product. */
  readonly id = input<string>();
  private readonly productId = computed(() => this.id() || null);

  protected readonly data = rxResource({
    params: () => ({ id: this.productId() }),
    stream: ({ params: { id } }) =>
      forkJoin({
        product: id === null ? of(null) : this.service.get(id),
        brands: this.brands.getAll(),
        categories: this.categories.getAll(),
        attributes: this.attributes.getAll(),
      }),
  });
  /** For the heading, which follows the saved name. */
  protected readonly current = linkedSignal<Product | null>(() =>
    this.data.hasValue() ? this.data.value().product : null,
  );

  canLeave(): boolean | Promise<boolean> {
    return !this.form()?.hasChanges() || this.confirmation().ask();
  }

  protected warnBeforeClosing(event: BeforeUnloadEvent): void {
    if (this.form()?.hasChanges()) {
      event.preventDefault();
    }
  }

  protected show(product: Product): void {
    if (this.productId() !== null) {
      this.current.set(product);
      return;
    }
    // Continues with the images. Going back must not return to an empty form.
    void this.router.navigate(
      this.session.can('products.update')
        ? ['/admin/products', product.id, 'edit']
        : ['/admin/products'],
      { replaceUrl: true },
    );
  }
}
