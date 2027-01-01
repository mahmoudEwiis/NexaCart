import { LiveAnnouncer } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { FormControl } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { Tag } from 'primeng/tag';
import { Observable, firstValueFrom } from 'rxjs';
import { ApiError, errorKey } from '../../../../core/api/models/api-error';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import { MAX_IMAGES, ProductImage } from '../../../../core/catalog/product.models';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import en from '../../../../core/i18n/translations/en.json';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { DropZone } from '../../../../shared/components/drop-zone/drop-zone';
import { IMAGE_TYPES, ImageChange, imageFile } from '../../../../shared/forms/image-change';

interface Problem {
  /** The file, when it is about one. */
  readonly file: string | null;
  readonly text: TranslationKey;
}

/** The images of a product. Every change is saved at once, apart from the form. */
@Component({
  selector: 'app-product-images',
  imports: [ButtonDirective, ConfirmDialog, DropZone, Message, Tag],
  templateUrl: './product-images.html',
  styleUrl: './product-images.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductImages {
  private readonly toast = inject(ToastService);
  private readonly service = inject(ProductAdminService);
  private readonly announcer = inject(LiveAnnouncer);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly t = inject(I18nService).t;
  protected readonly accept = IMAGE_TYPES.join(',');
  protected readonly maxImages = MAX_IMAGES;

  readonly productId = input.required<number>();
  /** The saved ones. */
  readonly initial = input.required<readonly ProductImage[]>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly images = linkedSignal(() => this.initial());
  protected readonly full = computed(() => this.images().length >= MAX_IMAGES);
  protected readonly busy = signal(false);
  protected readonly progress = signal<{ current: number; total: number } | null>(null);
  protected readonly problems = signal<readonly Problem[]>([]);
  protected readonly toDelete = signal<ProductImage | null>(null);

  protected async upload(files: readonly File[]): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.problems.set([]);
    // One by one, so they keep the order in which they were chosen.
    for (const [index, file] of files.entries()) {
      this.progress.set({ current: index + 1, total: files.length });
      const mistake = Object.keys(imageFile(new FormControl<ImageChange>(file)) ?? {})[0] as
        string | undefined;
      if (mistake) {
        this.report(file.name, textOf(mistake));
        continue;
      }
      try {
        this.images.set(await firstValueFrom(this.service.addImage(this.productId(), file)));
      } catch (error) {
        const field = error instanceof ApiError ? error.fields[0]?.code : undefined;
        this.report(file.name, field ? textOf(field) : errorKey(error));
      }
    }
    this.progress.set(null);
    this.busy.set(false);
  }

  protected async makePrimary(image: ProductImage): Promise<void> {
    // The button that was pressed is about to disappear.
    if (await this.change(this.service.setPrimaryImage(this.productId(), image.id))) {
      this.toast.success('product.primarySaved');
      this.heading().nativeElement.focus();
    }
  }

  protected async move(image: ProductImage, step: -1 | 1): Promise<void> {
    const ids = this.images().map(({ id }) => id);
    const from = ids.indexOf(image.id);
    const to = from + step;
    if (to < 0 || to >= ids.length) {
      return;
    }
    ids.splice(from, 1);
    ids.splice(to, 0, image.id);

    if (await this.change(this.service.arrangeImages(this.productId(), ids))) {
      void this.announcer.announce(
        this.t('product.imageMoved', { place: to + 1, total: ids.length }),
      );
      // Moving the image in the page takes the focus away from its button.
      afterNextRender(
        () => this.host.querySelector<HTMLElement>(`[data-move="${image.id}:${step}"]`)?.focus(),
        { injector: this.injector },
      );
    }
  }

  protected async delete(image: ProductImage): Promise<void> {
    this.toDelete.set(image);
    if (
      (await this.confirmation().ask()) &&
      (await this.change(this.service.deleteImage(this.productId(), image.id)))
    ) {
      this.toast.success('form.deleted');
      this.heading().nativeElement.focus();
    }
  }

  private async change(request: Observable<readonly ProductImage[]>): Promise<boolean> {
    if (this.busy()) {
      return false;
    }
    this.busy.set(true);
    this.problems.set([]);
    try {
      this.images.set(await firstValueFrom(request));
      return true;
    } catch (error) {
      this.report(null, errorKey(error));
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  private report(file: string | null, text: TranslationKey): void {
    this.problems.update((all) => [...all, { file, text }]);
  }
}

function textOf(code: string): TranslationKey {
  const key = `validation.${code}`;
  return key in en ? (key as TranslationKey) : 'validation.invalid';
}
