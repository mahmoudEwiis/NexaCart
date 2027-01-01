import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  AdminOrder,
  AdminOrderSummary,
  CARRIER_MAX_LENGTH,
  TRACKING_MAX_LENGTH,
} from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { NOTE_MAX_LENGTH, OrderStatus } from '../../../../core/orders/order.models';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

/** What an employee can do with an order: move it to a status, correct the shipment, or record its cash. */
export type OrderAction = Exclude<OrderStatus, 'Pending'> | 'Shipment' | 'Cash';

export const ORDER_ACTION_ICONS: Readonly<Record<OrderAction, string>> = {
  Confirmed: 'pi-check',
  Processing: 'pi-box',
  Shipped: 'pi-truck',
  Delivered: 'pi-home',
  Cancelled: 'pi-times',
  Returned: 'pi-undo',
  Shipment: 'pi-pencil',
  Cash: 'pi-wallet',
};

/** What the dialog has to know of an order. The list and the page of an order both have it. */
export type ChangingOrder = Pick<
  AdminOrderSummary,
  'id' | 'number' | 'grandTotal' | 'shipment' | 'version'
>;

/** Asks what an action needs to know, and does it. */
@Component({
  selector: 'app-order-dialog',
  imports: [FormDialog, TextField, TextareaField],
  templateUrl: './order-dialog.html',
  styleUrl: './order-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderDialog {
  private readonly service = inject(AdminOrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly order = signal<ChangingOrder | null>(null);
  private readonly action = signal<OrderAction>('Confirmed');
  private saved: AdminOrder | null = null;

  protected readonly heading = computed(() => `orders.do.${this.action()}` as const);
  protected readonly explanation = computed(() => `orders.explain.${this.action()}` as const);
  protected readonly shipping = computed(() => ['Shipped', 'Shipment'].includes(this.action()));
  protected readonly reasonNeeded = computed(() =>
    ['Cancelled', 'Returned'].includes(this.action()),
  );
  protected readonly notable = computed(() => !['Shipment', 'Cash'].includes(this.action()));

  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly form = this.fb.group({
    shipment: this.fb.group({
      carrierName: ['', [notEmpty, maximumLength(CARRIER_MAX_LENGTH)]],
      trackingNumber: ['', maximumLength(TRACKING_MAX_LENGTH)],
    }),
    note: ['', maximumLength(NOTE_MAX_LENGTH)],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.saved = await firstValueFrom(this.send(this.order()!));
    this.dialog().close();
  });

  /** Resolves to the changed order, or to null when nothing was changed. */
  async open(action: OrderAction, order: ChangingOrder): Promise<AdminOrder | null> {
    this.action.set(action);
    this.order.set(order);
    this.saved = null;
    this.submission.clear();

    const { shipment, note } = this.form.controls;
    this.form.reset({
      shipment: {
        carrierName: order.shipment?.carrierName ?? '',
        trackingNumber: order.shipment?.trackingNumber ?? '',
      },
      note: '',
    });
    // A disabled field is never invalid.
    if (this.shipping()) {
      shipment.enable();
    } else {
      shipment.disable();
    }
    note.setValidators(
      this.reasonNeeded()
        ? [notEmpty, maximumLength(NOTE_MAX_LENGTH)]
        : [maximumLength(NOTE_MAX_LENGTH)],
    );
    note.updateValueAndValidity();

    await this.dialog().open();
    return this.saved;
  }

  private send({ id, version }: ChangingOrder) {
    const action = this.action();
    const { shipment, note } = this.form.getRawValue();
    const sent = {
      carrierName: shipment.carrierName.trim(),
      trackingNumber: shipment.trackingNumber.trim() || null,
    };
    switch (action) {
      case 'Cash':
        return this.service.collectCash(id, version);
      case 'Shipment':
        return this.service.setShipment(id, version, sent);
      default:
        return this.service.changeStatus(id, version, {
          status: action,
          note: note.trim() || null,
          shipment: this.shipping() ? sent : null,
        });
    }
  }
}
