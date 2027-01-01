import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom, forkJoin, of } from 'rxjs';
import { CategoryAdminService } from '../../../../core/catalog/category-admin.service';
import { possibleParents, toCategoryTree } from '../../../../core/catalog/category-tree';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { displayOrder, notEmpty } from '../../../../shared/forms/validators';
import {
  CatalogFields,
  catalogControls,
  catalogValues,
  saveImage,
} from '../catalog-fields/catalog-fields';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Adds a category or changes one. */
@Component({
  selector: 'app-category-editor',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    CatalogFields,
    LoadError,
    Message,
    SelectField,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './category-editor.html',
  styleUrl: './category-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryEditor {
  private readonly service = inject(CategoryAdminService);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly t = this.i18n.t;

  /** From the route. Missing for a new category. */
  readonly id = input<string>();
  /** From the query, to add a subcategory. */
  readonly parentId = input<string>();
  private readonly categoryId = computed(() => (this.id() ? Number(this.id()) : null));
  /** The category that this page added, when saving its image failed after that. */
  private addedId: number | null = null;

  protected readonly data = rxResource({
    params: () => ({ id: this.categoryId() }),
    stream: ({ params: { id } }) =>
      forkJoin({
        category: id === null ? of(null) : this.service.get(id),
        all: this.service.getAll(),
      }),
  });

  protected readonly parentOptions = computed(() => {
    const all = this.data.hasValue() ? this.data.value().all : [];
    return [
      { value: '', label: this.t('category.topLevel') },
      ...possibleParents(toCategoryTree(all), this.categoryId()).map(({ category, path }) => ({
        value: String(category.id),
        label: path.map((step) => this.i18n.nameOf(step)).join(' › '),
      })),
    ];
  });

  protected readonly form = this.fb.group({
    ...catalogControls(this.fb),
    parentId: [''],
    displayOrder: ['0', [notEmpty, displayOrder]],
  });

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      const { file, ...values } = this.form.getRawValue();
      const details = {
        ...values,
        parentId: values.parentId ? Number(values.parentId) : null,
        displayOrder: Number(values.displayOrder),
      };
      try {
        const { id } = await firstValueFrom(
          this.service.save(details, this.categoryId() ?? this.addedId),
        );
        this.addedId = id;
        await saveImage(this.service, id, file);
      } catch (error) {
        throw asFieldError(error, {
          slug_taken: 'slug',
          category_cycle: 'parentId',
          category_too_deep: 'parentId',
          parent_not_found: 'parentId',
        });
      }
      await this.router.navigateByUrl('/admin/categories');
    },
    'orders.saved',
  );

  constructor() {
    effect(() => {
      if (!this.data.hasValue()) {
        return;
      }
      const { category, all } = this.data.value();
      if (category) {
        this.form.patchValue({
          ...catalogValues(category),
          parentId: String(category.parentId ?? ''),
          displayOrder: String(category.displayOrder),
        });
      } else if (all.some((parent) => String(parent.id) === this.parentId())) {
        this.form.patchValue({ parentId: this.parentId() });
      }
    });
  }
}
