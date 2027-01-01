import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { GalleriaModule } from 'primeng/galleria';
import { ProductImage } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** How much larger the image gets. The same as in the styles. */
const ZOOM = 2.5;
/** A finger that moved less than this, in pixels, tapped. */
const TAP = 8;
/** How far an arrow key moves the zoomed image, in percent. */
const STEP = 20;

/**
 * One large image, which a mouse, a finger or the keyboard can look at closely, and small ones to choose it with. The small ones aren't those of PrimeNG: it writes a style sheet for
 * them as HTML, which the security policy of the store forbids, and a keyboard or a screen reader can't use them well.
 */
@Component({
  selector: 'app-product-gallery',
  imports: [GalleriaModule],
  templateUrl: './product-gallery.html',
  styleUrl: './product-gallery.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductGallery {
  protected readonly t = inject(I18nService).t;

  readonly images = input.required<readonly ProductImage[]>();
  readonly alt = input.required<string>();

  /** PrimeNG asks for a list that may change. */
  protected readonly slides = computed(() => [...this.images()]);
  protected readonly index = linkedSignal(() =>
    Math.max(
      0,
      this.images().findIndex((image) => image.isPrimary),
    ),
  );
  /** Another image starts at its normal size. */
  protected readonly zoomed = linkedSignal({ source: this.index, computation: () => false });
  /** The part of the image that stays in place while it grows, in percent. */
  protected readonly point = signal({ x: 50, y: 50 });
  private finger: { readonly x: number; readonly y: number; moved: boolean } | null = null;

  /** PrimeNG calls these buttons navigation, and gives them no name. */
  protected readonly attributes = computed(() => ({
    prevButton: { role: 'button', 'aria-label': this.t('productPage.previousImage') },
    nextButton: { role: 'button', 'aria-label': this.t('productPage.nextImage') },
  }));

  protected press(event: PointerEvent): void {
    // Not on the arrows, which show another image.
    this.finger =
      event.pointerType !== 'mouse' && event.target instanceof HTMLImageElement
        ? { x: event.clientX, y: event.clientY, moved: false }
        : null;
  }

  /** The image follows a mouse that is above it, and a finger that pulls it. */
  protected move(event: PointerEvent): void {
    const { left, top, width, height } = (
      event.currentTarget as HTMLElement
    ).getBoundingClientRect();
    if (event.pointerType === 'mouse') {
      this.look(((event.clientX - left) / width) * 100, ((event.clientY - top) / height) * 100);
      this.zoomed.set(true);
      return;
    }

    if (!this.finger) {
      return;
    }
    const { x, y, moved } = this.finger;
    const [right, down] = [event.clientX - x, event.clientY - y];
    if (!moved && Math.hypot(right, down) < TAP) {
      return;
    }
    this.finger = { x: event.clientX, y: event.clientY, moved: true };
    if (this.zoomed()) {
      const { x: fromLeft, y: fromTop } = this.point();
      const hidden = ZOOM - 1;
      this.look(
        fromLeft - ((right / width) * 100) / hidden,
        fromTop - ((down / height) * 100) / hidden,
      );
    }
  }

  protected release(event: PointerEvent): void {
    const tapped = this.finger && !this.finger.moved;
    this.finger = null;
    if (!tapped) {
      return;
    }
    if (!this.zoomed()) {
      const { left, top, width, height } = (
        event.currentTarget as HTMLElement
      ).getBoundingClientRect();
      this.look(((event.clientX - left) / width) * 100, ((event.clientY - top) / height) * 100);
    }
    this.zoomed.update((zoomed) => !zoomed);
  }

  protected leave(event: PointerEvent): void {
    this.finger = null;
    if (event.pointerType === 'mouse') {
      this.zoomed.set(false);
    }
  }

  protected toggle(): void {
    this.look(50, 50);
    this.zoomed.update((zoomed) => !zoomed);
  }

  protected steer(event: KeyboardEvent): void {
    const steps: Readonly<Record<string, readonly [number, number]>> = {
      ArrowLeft: [-STEP, 0],
      ArrowRight: [STEP, 0],
      ArrowUp: [0, -STEP],
      ArrowDown: [0, STEP],
    };
    const step = steps[event.key];
    if (this.zoomed() && step) {
      // The page would scroll.
      event.preventDefault();
      const { x, y } = this.point();
      this.look(x + step[0], y + step[1]);
    }
  }

  private look(x: number, y: number): void {
    const inside = (value: number) => Math.min(100, Math.max(0, value));
    this.point.set({ x: inside(x), y: inside(y) });
  }
}
