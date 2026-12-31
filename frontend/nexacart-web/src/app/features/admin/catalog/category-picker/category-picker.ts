import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { Category } from '../../../../core/catalog/catalog.models';
import { flattenTree, toCategoryTree } from '../../../../core/catalog/category-tree';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** Any number of categories, shown as the tree that they form. */
@Component({
  selector: 'app-category-picker',
  template: `
    <fieldset [attr.aria-describedby]="describedBy()">
      <legend>{{ t(label()) }}</legend>
      <ul>
        @for (node of nodes(); track node.category.id) {
          <li [style.--level]="node.path.length">
            <label>
              <input
                type="checkbox"
                [attr.name]="name()"
                [checked]="control().value.includes(node.category.id)"
                [attr.aria-label]="pathOf(node.path)"
                (change)="toggle(node.category.id)"
              />
              <bdi>{{ i18n.nameOf(node.category) }}</bdi>
              @if (!node.category.isActive) {
                <span class="hidden">({{ t('catalog.hidden') }})</span>
              }
            </label>
          </li>
        } @empty {
          <li>{{ t('category.none') }}</li>
        }
      </ul>
    </fieldset>
    @if (error(); as text) {
      <p class="error" id="{{ name() }}-error">{{ t(text) }}</p>
    }
  `,
  styleUrl: './category-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryPicker extends FormField<readonly number[]> {
  protected readonly i18n = inject(I18nService);

  readonly categories = input.required<readonly Category[]>();
  protected readonly nodes = computed(() => flattenTree(toCategoryTree(this.categories())));

  protected pathOf(path: readonly Category[]): string {
    return path.map((step) => this.i18n.nameOf(step)).join(' › ');
  }

  protected toggle(id: number): void {
    const chosen = this.control().value;
    this.control().markAsDirty();
    this.control().markAsTouched();
    this.control().setValue(
      chosen.includes(id) ? chosen.filter((other) => other !== id) : [...chosen, id],
    );
  }
}
