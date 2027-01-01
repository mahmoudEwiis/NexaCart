import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  linkedSignal,
  untracked,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import {
  FormArray,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
} from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SettingsAdminService } from '../../../../core/settings/settings-admin.service';
import { ShippingRate } from '../../../../core/settings/settings.models';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { notEmpty, shippingPrice } from '../../../../shared/forms/validators';
import { SettingsPage } from '../settings-page';

/** What delivery to each governorate costs. The fields are in the order of the governorates. */
@Component({
  selector: 'app-shipping-prices',
  imports: [
    ReactiveFormsModule,
    ButtonDirective,
    ConfirmDialog,
    ListSkeleton,
    LoadError,
    Message,
    TextField,
  ],
  templateUrl: './shipping-prices.html',
  styleUrl: './shipping-prices.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShippingPrices extends SettingsPage {
  private readonly service = inject(SettingsAdminService);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  protected readonly data = rxResource({ stream: () => this.service.shippingRates() });
  /** What the server has. */
  protected readonly rates = linkedSignal<readonly ShippingRate[]>(() =>
    this.data.hasValue() ? this.data.value() : [],
  );
  protected readonly delivered = computed(
    () => this.rates().filter(({ price }) => price !== null).length,
  );

  protected readonly form = this.fb.group({
    rates: new FormArray<FormGroup<{ price: FormControl<string> }>>([]),
  });
  protected readonly submission = formSubmission(
    this.form,
    async () => {
      const prices = this.form.getRawValue().rates;
      this.rates.set(
        await firstValueFrom(
          this.service.saveShippingRates(
            this.rates().map(({ governorate }, index) => ({
              governorateId: governorate.id,
              price: prices[index].price === '' ? null : Number(prices[index].price),
            })),
          ),
        ),
      );
      this.show();
    },
    'settings.saved',
  );

  protected readonly fillForm = this.fb.group({ fillPrice: ['', [notEmpty, shippingPrice]] });
  protected readonly fillSubmission = formSubmission(this.fillForm, () => {
    const { fillPrice } = this.fillForm.getRawValue();
    for (const { price } of this.form.controls.rates.controls.map(({ controls }) => controls)) {
      if (price.value === '') {
        price.setValue(fillPrice);
      }
    }
    this.fillForm.reset();
    return Promise.resolve();
  });

  constructor() {
    super();
    effect(() => {
      if (this.data.hasValue()) {
        // Not again after saving, which shows the result itself.
        untracked(() => this.show());
      }
    });
  }

  private show(): void {
    const { rates } = this.form.controls;
    this.rates().forEach(({ price }, index) => {
      const value = String(price ?? '');
      if (index < rates.length) {
        rates.at(index).setValue({ price: value });
      } else {
        rates.push(this.fb.group({ price: [value, shippingPrice] }));
      }
    });
    this.markSaved();
  }
}
