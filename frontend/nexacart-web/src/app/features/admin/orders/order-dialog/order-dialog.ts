import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  AdminOrder,
  CARRIER_MAX_LENGTH,
  TRACKING_MAX_LENGTH,
} from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { NOTE_MAX_LENGTH, OrderStatus } from '../../../../core/orders/order.models';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

/** What an employee can do with an order: move it to a status, correct the shipment, or record its cash. */
export type OrderAction = Exclude<OrderStatus, 'Pending'> | 'Shipment' | 'Cash';

/** Asks what an action needs to know, and does it. */
@Component({
  selector: 'app-order-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextField, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="order-dialog-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="order-dialog-heading">{{ t(heading()) }}</h1>
        @if (details(); as details) {
          <p>
            {{ t('order.number') }}&ngsp; <bdi>{{ details.order.number }}</bdi> ·
            <bdi>{{ i18n.formatPrice(details.order.grandTotal) }}</bdi>
          </p>
        }
        <p>{{ t(explanation()) }}</p>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        @if (shipping()) {
          <app-text-field
            name="shipment.carrierName"
            label="field.carrier"
            hint="field.carrier.hint"
            [control]="form.controls.shipment.controls.carrierName"
          />
          <app-text-field
            name="shipment.trackingNumber"
            type="code"
            label="field.trackingNumber"
            [required]="false"
            [control]="form.controls.shipment.controls.trackingNumber"
          />
        }
        @if (reasonNeeded()) {
          <app-textarea-field
            name="note"
            label="field.reason"
            hint="field.note.hint"
            [control]="form.controls.note"
          />
        } @else if (notable()) {
          <app-textarea-field
            name="note"
            label="field.note"
            hint="field.note.hint"
            [required]="false"
            [control]="form.controls.note"
          />
        }
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('orders.back') }}
          </button>
          <button
            pButton
            type="submit"
            [severity]="reasonNeeded() ? 'danger' : 'primary'"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t(heading()) }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderDialog {
  private readonly service = inject(AdminOrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly details = signal<AdminOrder | null>(null);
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
    this.saved = await firstValueFrom(this.send(this.details()!));
    this.dialog().nativeElement.close();
  });

  /** Resolves to the changed order, or to null when nothing was changed. */
  open(action: OrderAction, details: AdminOrder): Promise<AdminOrder | null> {
    this.action.set(action);
    this.details.set(details);
    this.saved = null;
    this.submission.clear();

    const { shipment, note } = this.form.controls;
    this.form.reset({
      shipment: {
        carrierName: details.order.shipment?.carrierName ?? '',
        trackingNumber: details.order.shipment?.trackingNumber ?? '',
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

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }

  private send({ order: { id }, version }: AdminOrder) {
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
