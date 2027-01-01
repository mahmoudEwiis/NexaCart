import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { BrandAdminService } from '../../../../core/catalog/brand-admin.service';
import { Brand } from '../../../../core/catalog/catalog.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TextField } from '../../../../shared/components/text-field/text-field';

@Component({
  selector: 'app-brands',
  imports: [
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    EmptyState,
    ListSkeleton,
    LoadError,
    TableModule,
    Tag,
    TextField,
  ],
  templateUrl: './brands.html',
  styleUrl: './brands.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Brands {
  private readonly toast = inject(ToastService);
  private readonly service = inject(BrandAdminService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly brands = rxResource({ stream: () => this.service.getAll() });
  protected readonly busy = signal(false);
  protected readonly toDelete = signal<Brand | null>(null);

  protected readonly search = inject(NonNullableFormBuilder).control('');
  private readonly searched = toSignal(this.search.valueChanges, { initialValue: '' });
  protected readonly matches = computed(() => {
    const text = this.searched().trim().toLowerCase();
    return (this.brands.value() ?? []).filter(({ name, nameAr }) =>
      `${name}\n${nameAr ?? ''}`.toLowerCase().includes(text),
    );
  });

  protected async delete(brand: Brand): Promise<void> {
    this.toDelete.set(brand);
    if (!(await this.confirmation().ask())) {
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.service.delete(brand.id));
      this.toast.success('form.deleted');
      // The button that was pressed is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      this.brands.reload();
    }
  }
}
