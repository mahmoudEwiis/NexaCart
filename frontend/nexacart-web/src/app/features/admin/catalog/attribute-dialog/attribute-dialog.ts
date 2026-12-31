import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { AttributeAdminService } from '../../../../core/catalog/attribute-admin.service';
import { ProductAttribute } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

const NAME_MAX_LENGTH = 50;

/** Adds an attribute or renames one, without leaving the page. */
@Component({
  selector: 'app-attribute-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextField],
  template: `
    <dialog #dialog aria-labelledby="attribute-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="attribute-heading">{{ t(edited() ? 'attribute.edit' : 'attribute.add') }}</h1>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-text-field
          name="attributeName"
          label="field.name"
          hint="field.attributeName.hint"
          [control]="form.controls.attributeName"
        />
        <app-text-field
          name="attributeNameAr"
          label="field.nameAr"
          [required]="false"
          [control]="form.controls.attributeNameAr"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('form.cancel') }}
          </button>
          <button
            pButton
            type="submit"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t('form.save') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AttributeDialog {
  private readonly service = inject(AttributeAdminService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly edited = signal<ProductAttribute | null>(null);
  private saved: ProductAttribute | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    attributeName: ['', [notEmpty, maximumLength(NAME_MAX_LENGTH)]],
    attributeNameAr: ['', maximumLength(NAME_MAX_LENGTH)],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    const { attributeName, attributeNameAr } = this.form.getRawValue();
    try {
      this.saved = await firstValueFrom(
        this.service.save(
          { name: attributeName, nameAr: attributeNameAr },
          this.edited()?.id ?? null,
        ),
      );
    } catch (error) {
      throw asFieldError(error, { attribute_name_taken: 'attributeName' });
    }
    this.dialog().nativeElement.close();
  });

  /** Resolves to what was saved, or to null when the user cancels. */
  open(attribute: ProductAttribute | null = null): Promise<ProductAttribute | null> {
    this.edited.set(attribute);
    this.saved = null;
    this.submission.clear();
    this.form.reset({
      attributeName: attribute?.name ?? '',
      attributeNameAr: attribute?.nameAr ?? '',
    });

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }
}
