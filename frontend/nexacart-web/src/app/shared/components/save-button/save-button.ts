import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { errorKey } from '../../../core/api/models/api-error';
import { SessionService } from '../../../core/auth/services/session.service';
import { CatalogReference } from '../../../core/catalog/product.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { WishlistService } from '../../../core/wishlist/wishlist.service';

/** Saves a product to the wishlist, or removes it. Guests are asked to sign in first. */
@Component({
  selector: 'app-save-button',
  template: `
    <button
      type="button"
      [class.icon-button]="!withText()"
      [class.text-button]="withText()"
      [attr.aria-pressed]="saved()"
      [attr.aria-label]="withText() ? null : label()"
      [title]="withText() ? '' : t('wishlist.save')"
      (click)="toggle()"
    >
      <i class="pi {{ saved() ? 'pi-heart-fill' : 'pi-heart' }}" aria-hidden="true"></i>
      @if (withText()) {
        {{ t('wishlist.save') }}
      }
    </button>
    @if (error(); as text) {
      <p role="alert">{{ t(text) }}</p>
    }
  `,
  styleUrl: './save-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SaveButton {
  private readonly wishlist = inject(WishlistService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly product = input.required<CatalogReference>();
  /** Otherwise there is only an icon. */
  readonly withText = input(false);

  private readonly productId = computed(() => this.product().id);
  protected readonly saved = computed(() => this.wishlist.has(this.productId()));
  protected readonly label = computed(() =>
    this.t('wishlist.saveProduct', { name: this.i18n.nameOf(this.product()) }),
  );
  protected readonly error = linkedSignal<number, TranslationKey | null>({
    source: this.productId,
    computation: () => null,
  });
  private readonly busy = signal(false);

  protected async toggle(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await this.session.restore();
      if (this.session.user()) {
        await this.wishlist.set(this.productId(), !this.saved());
      } else {
        await this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      }
    } catch (error) {
      this.error.set(errorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
