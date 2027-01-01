import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Checkbox } from 'primeng/checkbox';
import { InputText } from 'primeng/inputtext';
import { errorKey } from '../../../../core/api/models/api-error';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import { CatalogReference } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { FormField } from '../../../../shared/components/form-field/form-field';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Any number of products, found by their name or SKU. Needs products.read. */
@Component({
  selector: 'app-product-picker',
  imports: [FormsModule, ButtonDirective, Checkbox, InputText, PageSkeleton],
  templateUrl: './product-picker.html',
  styleUrl: './product-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductPicker extends FormField<readonly CatalogReference[]> {
  private readonly service = inject(ProductAdminService);
  protected readonly i18n = inject(I18nService);
  protected readonly errorKey = errorKey;

  private readonly search = signal('');
  protected readonly found = rxResource({
    params: () => this.search() || undefined,
    stream: ({ params }) => this.service.find({ search: params, page: 1 }),
  });
  protected readonly more = computed(
    () => this.found.hasValue() && this.found.value().totalPages > 1,
  );

  /** This field is inside a form, and Enter must not send that. */
  protected onEnter(event: Event, text: string): void {
    event.preventDefault();
    if (!(event as KeyboardEvent).isComposing) {
      this.find(text);
    }
  }

  protected find(text: string): void {
    const search = text.trim();
    if (search === this.search()) {
      this.found.reload();
    } else {
      this.search.set(search);
    }
  }

  protected has(id: string): boolean {
    return this.control().value.some((product) => product.id === id);
  }

  protected toggle({ id, name, nameAr }: CatalogReference): void {
    const chosen = this.control().value;
    this.control().markAsDirty();
    this.control().markAsTouched();
    this.control().setValue(
      this.has(id)
        ? chosen.filter((product) => product.id !== id)
        : [...chosen, { id, name, nameAr }],
    );
  }

  /** The button that was pressed is gone afterwards. */
  protected remove(product: CatalogReference, next: HTMLElement): void {
    this.toggle(product);
    next.focus();
  }
}
