import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { IMAGE_TYPES, ImageChange } from '../../forms/image-change';
import { FormField } from '../form-field/form-field';

/** Shows an image and lets the user replace or remove it. Nothing is uploaded before the form is saved. */
@Component({
  selector: 'app-image-field',
  imports: [ButtonDirective],
  templateUrl: './image-field.html',
  styleUrls: ['../form-field/form-field.scss', './image-field.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImageField extends FormField<ImageChange> {
  /** The address of the saved image. */
  readonly current = input<string | null>(null);

  protected readonly accept = IMAGE_TYPES.join(',');
  private readonly change = signal<ImageChange>(null);
  private readonly chosenUrl = signal<string | null>(null);
  protected readonly shown = computed(() =>
    this.change() === null ? this.current() : this.chosenUrl(),
  );

  constructor() {
    super();
    inject(DestroyRef).onDestroy(() => this.releaseChosen());
  }

  protected choose(picker: HTMLInputElement): void {
    const file = picker.files?.[0];
    // Otherwise choosing the same file again would do nothing.
    picker.value = '';
    if (file) {
      this.apply(file);
      this.announceError();
    }
  }

  protected remove(): void {
    this.apply('removed');
  }

  private apply(change: ImageChange): void {
    this.control().markAsTouched();
    this.control().markAsDirty();
    this.control().setValue(change);

    this.releaseChosen();
    this.chosenUrl.set(
      change instanceof File && this.control().valid ? URL.createObjectURL(change) : null,
    );
    this.change.set(change);
  }

  private releaseChosen(): void {
    const url = this.chosenUrl();
    if (url) {
      URL.revokeObjectURL(url);
    }
  }
}
