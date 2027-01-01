import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  untracked,
} from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/api/models/api-error';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderItem } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import {
  COMMENT_MAX_LENGTH,
  RETURN_REASONS,
  ReturnReason,
} from '../../../core/orders/return.models';
import { ReturnService } from '../../../core/orders/return.service';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { SelectField } from '../../../shared/components/select-field/select-field';
import { TextareaField } from '../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../shared/forms/validators';
import { Message } from 'primeng/message';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';
import { QuantityField } from '../../../shared/components/quantity-field/quantity-field';

/** Asks the store to take back some items of a delivered order. */
@Component({
  selector: 'app-return-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    LoadError,
    SelectField,
    TextareaField,
    Message,
    ListSkeleton,
    QuantityField,
  ],
  templateUrl: './return-page.html',
  styleUrl: './return-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnPage {
  private readonly returns = inject(ReturnService);
  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** The order, from the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });
  protected readonly items = computed(() =>
    this.order.hasValue()
      ? this.order.value().items.filter(({ returnableQuantity }) => returnableQuantity > 0)
      : [],
  );

  private readonly fb = inject(NonNullableFormBuilder);
  /** By the id of the item. */
  private readonly quantities = this.fb.record<number>({});
  protected readonly form = this.fb.group({
    quantities: this.quantities,
    reason: this.fb.control<ReturnReason | ''>('', notEmpty),
    comment: ['', [maximumLength(COMMENT_MAX_LENGTH), neededForOther]],
  });
  protected readonly reasons = computed(() =>
    RETURN_REASONS.map((reason) => ({ value: reason, label: this.t(`return.reason.${reason}`) })),
  );
  private readonly reason = toSignal(this.form.controls.reason.valueChanges, { initialValue: '' });
  protected readonly commentNeeded = computed(() => this.reason() === 'Other');

  protected readonly submission = formSubmission(this.form, async () => {
    const { quantities, reason, comment } = this.form.getRawValue();
    const items = Object.entries(quantities)
      .filter(([, quantity]) => quantity > 0)
      .map(([id, quantity]) => ({ orderItemId: Number(id), quantity }));
    if (items.length === 0) {
      throw new ApiError(400, 'return_items');
    }

    const orderId = Number(this.id());
    try {
      await firstValueFrom(
        this.returns.create({
          orderId,
          reason: reason as ReturnReason,
          comment: comment.trim() || null,
          items,
        }),
      );
    } catch (error) {
      // Shows what can be returned now.
      this.order.reload();
      throw error;
    }
    // Going back must not lead to a form that was already sent.
    await this.router.navigate(['/account/orders', orderId], { replaceUrl: true });
  });

  constructor() {
    effect(() => {
      const items = this.items();
      untracked(() => this.offer(items));
    });
    this.form.controls.reason.valueChanges.subscribe(() =>
      this.form.controls.comment.updateValueAndValidity(),
    );
  }

  protected controlOf(item: OrderItem): FormControl<number> | null {
    return this.quantities.controls[item.id] ?? null;
  }

  /** Keeps what the customer chose, as far as it is still possible. */
  private offer(items: readonly OrderItem[]): void {
    const quantities = this.quantities;
    const chosen = quantities.getRawValue();
    for (const id of Object.keys(quantities.controls)) {
      quantities.removeControl(id);
    }
    for (const { id, returnableQuantity } of items) {
      // With a single item there is no question which one it is.
      const quantity = chosen[id] ?? (items.length === 1 ? 1 : 0);
      quantities.addControl(String(id), this.fb.control(Math.min(quantity, returnableQuantity)));
    }
  }
}

/** Without words, nobody knows what another reason is. */
function neededForOther(comment: AbstractControl<string>) {
  return comment.parent?.get('reason')?.value === 'Other' ? notEmpty(comment) : null;
}
