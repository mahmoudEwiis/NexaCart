import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { Category } from '../../../../core/catalog/catalog.models';
import { CategoryAdminService } from '../../../../core/catalog/category-admin.service';
import {
  CategoryNode,
  MAX_CATEGORY_DEPTH,
  flattenTree,
  toCategoryTree,
} from '../../../../core/catalog/category-tree';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';

@Component({
  selector: 'app-categories',
  imports: [
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    EmptyState,
    ListSkeleton,
    LoadError,
    TableModule,
    Tag,
  ],
  templateUrl: './categories.html',
  styleUrl: './categories.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Categories {
  private readonly toast = inject(ToastService);
  private readonly service = inject(CategoryAdminService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly maxDepth = MAX_CATEGORY_DEPTH;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly categories = rxResource({ stream: () => this.service.getAll() });
  /** Every category, followed by what is below it. */
  protected readonly nodes = computed(() => [
    ...flattenTree(toCategoryTree(this.categories.value() ?? [])),
  ]);
  protected readonly busy = signal(false);
  protected readonly toDelete = signal<Category | null>(null);

  /** Why customers don't see the category, if they don't. */
  protected hiddenReason({ category, path }: CategoryNode): TranslationKey | null {
    if (!category.isActive) {
      return 'catalog.hidden';
    }
    return path.every((ancestor) => ancestor.isActive) ? null : 'catalog.hiddenByParent';
  }

  /** Where a subcategory belongs, for who can't see how far in it starts. */
  protected parentsOf({ path }: CategoryNode): string {
    return path
      .slice(0, -1)
      .map((parent) => this.i18n.nameOf(parent))
      .join(' › ');
  }

  protected async delete(category: Category): Promise<void> {
    this.toDelete.set(category);
    if (!(await this.confirmation().ask())) {
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.service.delete(category.id));
      this.toast.success('form.deleted');
      // The button that was pressed is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      this.categories.reload();
    }
  }
}
