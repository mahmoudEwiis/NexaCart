import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  booleanAttribute,
  computed,
  inject,
  input,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { map } from 'rxjs';
import { I18nService } from '../../core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from '../../core/i18n/services/translated-title-strategy';
import { AdminOrderService } from '../../core/orders/admin-order.service';
import { addressOf, hasInvoice } from '../../core/orders/order.models';
import { OrderService } from '../../core/orders/order.service';
import { AddressLines } from '../../shared/components/address-lines/address-lines';
import { Brand } from '../../shared/components/brand/brand';
import { LoadError } from '../../shared/components/load-error/load-error';
import { PriceBreakdown } from '../../shared/components/price-breakdown/price-breakdown';
import { PageSkeleton } from '../../shared/components/page-skeleton/page-skeleton';

/** A page for the printer, which can also save it as a PDF. Has no menus around it. */
@Component({
  selector: 'app-invoice',
  imports: [
    RouterLink,
    ButtonDirective,
    AddressLines,
    Brand,
    LoadError,
    PriceBreakdown,
    PageSkeleton,
  ],
  templateUrl: './invoice.html',
  styleUrl: './invoice.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Invoice {
  private readonly orders = inject(OrderService);
  private readonly allOrders = inject(AdminOrderService);
  private readonly window = inject(DOCUMENT).defaultView!;
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly addressOf = addressOf;

  /** From the route. */
  readonly id = input.required<string>();
  /** From the data of the route: customers only get their own orders. */
  readonly forEmployees = input(false, { transform: booleanAttribute });

  protected readonly order = rxResource({
    params: () => ({ id: Number(this.id()), forEmployees: this.forEmployees() }),
    stream: ({ params: { id, forEmployees } }) =>
      forEmployees ? this.allOrders.get(id).pipe(map(({ order }) => order)) : this.orders.get(id),
  });
  protected readonly available = computed(
    () => this.order.hasValue() && hasInvoice(this.order.value()),
  );

  constructor() {
    // Browsers suggest the title as the name of the PDF.
    inject(TranslatedTitleStrategy).describePage(() =>
      this.order.hasValue() ? `${this.t('invoice.title')} ${this.order.value().number}` : null,
    );
  }

  protected print(): void {
    this.window.print();
  }
}
