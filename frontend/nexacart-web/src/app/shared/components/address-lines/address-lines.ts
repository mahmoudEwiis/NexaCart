import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService, LocalizedName } from '../../../core/i18n/services/i18n.service';
import { AddressDetails } from '../../../core/shipping/address.models';
import { localPhoneNumber } from '../../forms/validators';

/** Who gets a delivery, and where. Only has inline elements, so it can be a part of a label. */
@Component({
  selector: 'app-address-lines',
  templateUrl: './address-lines.html',
  styleUrl: './address-lines.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddressLines {
  protected readonly i18n = inject(I18nService);
  protected readonly localPhoneNumber = localPhoneNumber;

  readonly address = input.required<
    Omit<AddressDetails, 'governorateId'> & { readonly governorate: LocalizedName }
  >();
}
