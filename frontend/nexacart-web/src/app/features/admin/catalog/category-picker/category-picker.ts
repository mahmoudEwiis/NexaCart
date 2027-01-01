import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Checkbox } from 'primeng/checkbox';
import { Category } from '../../../../core/catalog/catalog.models';
import { flattenTree, toCategoryTree } from '../../../../core/catalog/category-tree';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** Any number of categories, shown as the tree that they form. */
@Component({
  selector: 'app-category-picker',
  imports: [ReactiveFormsModule, Checkbox],
  templateUrl: './category-picker.html',
  styleUrl: './category-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryPicker extends FormField<readonly string[]> {
  protected readonly i18n = inject(I18nService);

  readonly categories = input.required<readonly Category[]>();
  protected readonly nodes = computed(() => flattenTree(toCategoryTree(this.categories())));

  protected pathOf(path: readonly Category[]): string {
    return path.map((step) => this.i18n.nameOf(step)).join(' › ');
  }
}
