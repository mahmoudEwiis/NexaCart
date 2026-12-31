import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { FormControl, NonNullableFormBuilder } from '@angular/forms';
import { Observable, firstValueFrom } from 'rxjs';
import { CatalogDetails, StoredImage } from '../../../../core/catalog/catalog.models';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { CheckboxField } from '../../../../shared/components/checkbox-field/checkbox-field';
import { ImageField } from '../../../../shared/components/image-field/image-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { ImageChange, imageFile } from '../../../../shared/forms/image-change';
import { notEmpty, slug } from '../../../../shared/forms/validators';

/** The controls that categories and brands have in common. */
export const catalogControls = (fb: NonNullableFormBuilder) => ({
  name: ['', notEmpty],
  nameAr: [''],
  description: [''],
  descriptionAr: [''],
  slug: ['', slug],
  // Named like the field of the upload, so the server's errors about the image end up here.
  file: [null as ImageChange, imageFile],
  isActive: fb.control(true),
});

/** Fills the controls with what is saved. */
export const catalogValues = (item: CatalogDetails) => ({
  name: item.name,
  nameAr: item.nameAr ?? '',
  description: item.description ?? '',
  descriptionAr: item.descriptionAr ?? '',
  slug: item.slug ?? '',
  isActive: item.isActive,
});

interface ImageOwner {
  setImage(id: number, file: File): Observable<unknown>;
  removeImage(id: number): Observable<unknown>;
}

/** Sends the change to the image, if there is one. The category or brand must be saved first. */
export async function saveImage(
  service: ImageOwner,
  id: number,
  change: ImageChange,
): Promise<void> {
  if (change === 'removed') {
    await firstValueFrom(service.removeImage(id));
  } else if (change) {
    await firstValueFrom(service.setImage(id, change));
  }
}

interface CatalogFieldControls {
  readonly name: FormControl<string>;
  readonly nameAr: FormControl<string>;
  readonly description: FormControl<string>;
  readonly descriptionAr: FormControl<string>;
  readonly slug: FormControl<string>;
  readonly file: FormControl<ImageChange>;
  readonly isActive: FormControl<boolean>;
}

/** The fields that categories and brands have in common. Other fields go inside, after the names. */
@Component({
  selector: 'app-catalog-fields',
  imports: [CheckboxField, ImageField, TextField, TextareaField],
  templateUrl: './catalog-fields.html',
  styles: `
    :host {
      display: grid;
      gap: inherit;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CatalogFields {
  /** False while adding a new one. */
  readonly exists = input.required<boolean>();
  readonly controls = input.required<CatalogFieldControls>();
  readonly image = input.required<StoredImage | null>();
  readonly imageLabel = input.required<TranslationKey>();
  readonly activeHint = input.required<TranslationKey>();
}
