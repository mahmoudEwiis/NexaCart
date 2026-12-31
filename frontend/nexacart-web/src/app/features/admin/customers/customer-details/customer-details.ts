import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Customer, CustomerSummary } from '../../../../core/customers/customer.models';
import { CustomerService } from '../../../../core/customers/customer.service';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { OrderRows } from '../../orders/order-rows/order-rows';
import { DeactivateDialog } from '../../deactivate-dialog/deactivate-dialog';

/** One customer, with the orders and whether the account may be used. */
@Component({
  selector: 'app-customer-details',
  imports: [RouterLink, ButtonDirective, DeactivateDialog, LoadError, OrderRows, Pager],
  templateUrl: './customer-details.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../../../shared/styles/order.scss',
    './customer-details.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CustomerDetails {
  private readonly toast = inject(ToastService);
  private readonly service = inject(CustomerService);
  private readonly orderService = inject(AdminOrderService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(DeactivateDialog);

  /** From the route. */
  readonly id = input.required<string>();
  /** Of the orders. From the query of the address, where people can write anything. */
  readonly page = input<string>();

  protected readonly details = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.service.get(params),
  });
  private readonly canSeeOrders = computed(() => this.session.can('orders.read'));
  protected readonly orders = rxResource({
    params: () =>
      this.canSeeOrders()
        ? {
            customerId: Number(this.id()),
            page: Math.max(1, Math.trunc(Number(this.page())) || 1),
          }
        : undefined,
    stream: ({ params }) => this.orderService.find(params),
  });
  protected readonly canManage = computed(
    () =>
      this.session.can('customers.manage') &&
      this.details.hasValue() &&
      !this.details.value().isEmployee,
  );

  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<string, TranslationKey | null>({
    source: this.id,
    computation: () => null,
  });

  protected async activate(customer: CustomerSummary): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.error.set(null);
    this.busy.set(true);
    try {
      this.show(await firstValueFrom(this.service.activate(customer.id)));
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }

  protected async deactivate(customer: CustomerSummary): Promise<void> {
    this.error.set(null);
    const changed = await this.dialog().open(customer.fullName, (reason) =>
      this.service.deactivate(customer.id, reason),
    );
    if (changed) {
      this.show(changed);
    }
  }

  private show(changed: Customer): void {
    this.details.set(changed);
    this.toast.success('orders.saved');
    // The button that was pressed is gone.
    this.heading()?.nativeElement.focus();
  }
}
