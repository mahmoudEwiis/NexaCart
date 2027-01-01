export interface Governorate {
  readonly id: number;
  readonly nameEn: string;
  readonly nameAr: string;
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
  readonly id: string;
  readonly governorate: Governorate;
  readonly isDefault: boolean;
}
