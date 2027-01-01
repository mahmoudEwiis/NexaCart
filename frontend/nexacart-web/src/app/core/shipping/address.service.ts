import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { Address, AddressDetails, Governorate } from './address.models';

/** The signed-in user's saved addresses. */
@Injectable({ providedIn: 'root' })
export class AddressService {
  private readonly api = inject(ApiService);

  governorates(): Observable<readonly Governorate[]> {
    return this.api.get(['governorates']);
  }

  /** The default address comes first. */
  getAll(): Observable<readonly Address[]> {
    return this.api.get(['addresses']);
  }

  get(id: string): Observable<Address> {
    return this.api.get(['addresses', id]);
  }

  /** Adds an address, or replaces the one with this id. */
  save(details: AddressDetails, id: string | null): Observable<Address> {
    return id === null
      ? this.api.post(['addresses'], details)
      : this.api.put(['addresses', id], details);
  }

  setDefault(id: string): Observable<void> {
    return this.api.put(['addresses', id, 'default']);
  }

  delete(id: string): Observable<void> {
    return this.api.delete(['addresses', id]);
  }
}
