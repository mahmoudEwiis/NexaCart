import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../api/models/api-error';
import { ApiService } from '../api/services/api.service';
import { OPEN_PAGE } from '../open-page';

/** Pays the signed-in customer's orders online. */
@Injectable({ providedIn: 'root' })
export class PaymentService {
  private readonly api = inject(ApiService);
  private readonly openPage = inject(OPEN_PAGE);

  /** Leaves for the page of the payment provider, which sends the customer back to the payment page. */
  async pay(orderId: string): Promise<void> {
    const { checkoutUrl } = await firstValueFrom(
      this.api.post<{ readonly checkoutUrl: string | null }>(['payments', 'checkout'], { orderId }),
    );
    if (!checkoutUrl) {
      throw new ApiError(409, 'order_not_payable');
    }
    this.openPage(checkoutUrl);
  }
}
