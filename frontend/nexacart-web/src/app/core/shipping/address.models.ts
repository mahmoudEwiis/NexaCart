import { LocalizedName } from '../i18n/services/i18n.service';

export interface Governorate extends LocalizedName {
  readonly id: number;
}

export interface AddressDetails {
  readonly recipientName: string;
  readonly phoneNumber: string;
  readonly governorateId: number;
  readonly city: string;
  readonly street: string;
  readonly buildingNumber: string;
  readonly additionalDetails: string | null;
}

export interface Address extends Omit<AddressDetails, 'governorateId'> {
  readonly id: number;
  readonly governorate: Governorate;
  readonly isDefault: boolean;
}
