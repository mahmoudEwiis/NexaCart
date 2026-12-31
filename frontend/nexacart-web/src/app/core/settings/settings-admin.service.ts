import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { ShippingRate, ShippingRateChange, StoreSettings } from './settings.models';

@Injectable({ providedIn: 'root' })
export class SettingsAdminService {
  private readonly api = inject(ApiService);

  get(): Observable<StoreSettings> {
    return this.api.get(['admin', 'settings']);
  }

  save(settings: StoreSettings): Observable<StoreSettings> {
    return this.api.put(['admin', 'settings'], settings);
  }

  /** All governorates, also those without delivery. */
  shippingRates(): Observable<readonly ShippingRate[]> {
    return this.api.get(['admin', 'shipping-rates']);
  }

  /** Changes all these prices, or none of them. */
  saveShippingRates(rates: readonly ShippingRateChange[]): Observable<readonly ShippingRate[]> {
    return this.api.put(['admin', 'shipping-rates'], { rates });
  }
}
