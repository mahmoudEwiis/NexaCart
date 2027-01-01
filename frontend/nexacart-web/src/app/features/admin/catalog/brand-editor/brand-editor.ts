import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom, of } from 'rxjs';
import { BrandAdminService } from '../../../../core/catalog/brand-admin.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import {
  CatalogFields,
  catalogControls,
  catalogValues,
  saveImage,
} from '../catalog-fields/catalog-fields';

/** Adds a brand or changes one. */
@Component({
  selector: 'app-brand-editor',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    CatalogFields,
    ListSkeleton,
    LoadError,
    Message,
  ],
  templateUrl: './brand-editor.html',
  styleUrl: './brand-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BrandEditor {
  private readonly service = inject(BrandAdminService);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly t = inject(I18nService).t;

  /** From the route. Missing for a new brand. */
  readonly id = input<string>();
  private readonly brandId = computed(() => (this.id() ? Number(this.id()) : null));
  /** The brand that this page added, when saving its logo failed after that. */
  private addedId: number | null = null;

  protected readonly data = rxResource({
    params: () => ({ id: this.brandId() }),
    stream: ({ params: { id } }) => (id === null ? of(null) : this.service.get(id)),
  });

  protected readonly form = this.fb.group(catalogControls(this.fb));

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      const { file, ...details } = this.form.getRawValue();
      try {
        const { id } = await firstValueFrom(
          this.service.save(details, this.brandId() ?? this.addedId),
        );
        this.addedId = id;
        await saveImage(this.service, id, file);
      } catch (error) {
        throw asFieldError(error, { slug_taken: 'slug', brand_name_taken: 'name' });
      }
      await this.router.navigateByUrl('/admin/brands');
    },
    'orders.saved',
  );

  constructor() {
    effect(() => {
      const brand = this.data.hasValue() ? this.data.value() : null;
      if (brand) {
        this.form.patchValue(catalogValues(brand));
      }
    });
  }
}
