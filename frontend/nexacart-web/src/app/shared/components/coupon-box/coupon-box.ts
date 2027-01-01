import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { ApiError, errorKey } from '../../../core/api/models/api-error';
import { CartService } from '../../../core/cart/cart.service';
import { COUPON_PROBLEMS, CartCoupon } from '../../../core/coupons/coupon.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { asFieldError, formSubmission } from '../../forms/form-submission';
import { maximumLength, notEmpty } from '../../forms/validators';
import { TextField } from '../text-field/text-field';

/** The coupon of the cart, or a field to add one. Must not be inside a form. */
@Component({
  selector: 'app-coupon-box',
  imports: [ReactiveFormsModule, ButtonDirective, Message, TextField],
  templateUrl: './coupon-box.html',
  styleUrl: './coupon-box.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CouponBox {
  private readonly cart = inject(CartService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly problems = COUPON_PROBLEMS;

  readonly coupon = input.required<CartCoupon | null | undefined>();
  /** The cart has another price now. */
  readonly changed = output();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  protected readonly form = inject(NonNullableFormBuilder).group({
    code: ['', [notEmpty, maximumLength(30)]],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const { code } = this.form.getRawValue();
    try {
      await this.cart.applyCoupon(code.trim());
    } catch (error) {
      // Everything that is wrong with the coupon belongs to the field. The rest, such as no connection, doesn't.
      throw error instanceof ApiError && error.code.startsWith('coupon_')
        ? asFieldError(error, { [error.code]: 'code' })
        : error;
    }
    this.form.reset();
    this.finish();
  });

  protected readonly removing = signal(false);
  protected readonly removeError = signal<TranslationKey | null>(null);

  protected async remove(): Promise<void> {
    if (this.removing()) {
      return;
    }

    this.removing.set(true);
    this.removeError.set(null);
    try {
      await this.cart.removeCoupon();
      this.finish();
    } catch (error) {
      this.removeError.set(errorKey(error));
    } finally {
      this.removing.set(false);
    }
  }

  private finish(): void {
    // The button that was pressed is gone.
    this.heading().nativeElement.focus();
    this.changed.emit();
  }
}
