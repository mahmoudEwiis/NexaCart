import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService, LocalizedName } from '../../../core/i18n/services/i18n.service';
import { AddressDetails } from '../../../core/shipping/address.models';
import { localPhoneNumber } from '../../forms/validators';

/** Who gets a delivery, and where. Only has inline elements, so it can be a part of a label. */
@Component({
  selector: 'app-address-lines',
  template: `
    @let place = address();
    <bdi class="recipient">{{ place.recipientName }}</bdi>
    <bdi>{{ place.buildingNumber }} {{ place.street }}</bdi>
    <span
      ><bdi>{{ place.city }}</bdi
      >{{ i18n.t('address.separator') }}<bdi>{{ i18n.nameOf(place.governorate) }}</bdi></span
    >
    @if (place.additionalDetails) {
      <bdi class="soft">{{ place.additionalDetails }}</bdi>
    }
    <bdi class="soft">{{ localPhoneNumber(place.phoneNumber) }}</bdi>
  `,
  styles: `
    :host {
      display: grid;
      justify-items: start;
      overflow-wrap: anywhere;
    }

    .recipient {
      font-weight: 600;
    }

    .soft {
      color: var(--ink-soft);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddressLines {
  protected readonly i18n = inject(I18nService);
  protected readonly localPhoneNumber = localPhoneNumber;

  readonly address = input.required<
    Omit<AddressDetails, 'governorateId'> & { readonly governorate: LocalizedName }
  >();
}
