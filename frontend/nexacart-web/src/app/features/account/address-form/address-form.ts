import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { SessionService } from '../../../core/auth/services/session.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Address, Governorate } from '../../../core/shipping/address.models';
import { AddressService } from '../../../core/shipping/address.service';
import { SelectField } from '../../../shared/components/select-field/select-field';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { localPhoneNumber, notEmpty, phoneNumber } from '../../../shared/forms/validators';
import { Message } from 'primeng/message';

@Component({
  selector: 'app-address-form',
  imports: [ReactiveFormsModule, ButtonDirective, SelectField, TextField, Message],
  templateUrl: './address-form.html',
  styleUrl: './address-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddressForm implements OnInit {
  private readonly service = inject(AddressService);
  private readonly i18n = inject(I18nService);
  private readonly user = inject(SessionService).user;
  protected readonly t = this.i18n.t;

  /** Null to add a new one. */
  readonly address = input.required<Address | null>();
  readonly governorates = input.required<readonly Governorate[]>();
  readonly saved = output<Address>();
  readonly cancelled = output();

  protected readonly governorateOptions = computed(() =>
    this.governorates().map((governorate) => ({
      value: String(governorate.id),
      label: this.i18n.nameOf(governorate),
    })),
  );

  protected readonly form = inject(NonNullableFormBuilder).group({
    recipientName: ['', notEmpty],
    phoneNumber: ['', [notEmpty, phoneNumber]],
    governorateId: ['', notEmpty],
    city: ['', notEmpty],
    street: ['', notEmpty],
    buildingNumber: ['', notEmpty],
    additionalDetails: [''],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    const values = this.form.getRawValue();
    const details = { ...values, governorateId: Number(values.governorateId) };
    this.saved.emit(await firstValueFrom(this.service.save(details, this.address()?.id ?? null)));
  });

  ngOnInit(): void {
    const address = this.address();
    const user = this.user();
    // Most people order to themselves.
    this.form.patchValue(
      address
        ? {
            ...address,
            phoneNumber: localPhoneNumber(address.phoneNumber),
            governorateId: String(address.governorate.id),
            additionalDetails: address.additionalDetails ?? '',
          }
        : { recipientName: user?.fullName, phoneNumber: localPhoneNumber(user?.phoneNumber) },
    );
  }
}
