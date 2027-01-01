import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { AttributeAdminService } from '../../../../core/catalog/attribute-admin.service';
import { ProductAttribute } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { AttributeDialog } from '../attribute-dialog/attribute-dialog';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** What customers choose variants by, such as Color and Size. */
@Component({
  selector: 'app-attributes',
  imports: [
    RouterLink,
    ButtonDirective,
    AttributeDialog,
    ConfirmDialog,
    EmptyState,
    LoadError,
    TableModule,
    PageSkeleton,
  ],
  templateUrl: './attributes.html',
  styleUrl: './attributes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Attributes {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AttributeAdminService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);
  private readonly dialog = viewChild.required(AttributeDialog);

  protected readonly attributes = rxResource({ stream: () => this.service.getAll() });
  protected readonly busy = signal(false);
  protected readonly toDelete = signal<ProductAttribute | null>(null);

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(attributes: readonly ProductAttribute[]): ProductAttribute[] {
    return attributes as ProductAttribute[];
  }

  protected async edit(attribute: ProductAttribute | null): Promise<void> {
    if (await this.dialog().open(attribute)) {
      this.attributes.reload();
    }
  }

  protected async delete(attribute: ProductAttribute): Promise<void> {
    this.toDelete.set(attribute);
    if (!(await this.confirmation().ask())) {
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.service.delete(attribute.id));
      this.toast.success('form.deleted');
      // The button that was pressed is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      this.attributes.reload();
    }
  }
}
