import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { productManager, loginAs } from '../../testing/users';
import { ApiError } from '../api/models/api-error';
import { ApiService } from '../api/services/api.service';
import { Permission } from '../auth/models/auth.models';
import { SessionService } from '../auth/services/session.service';
import { AdminQueuesService } from './admin-queues.service';

type Call = (path: readonly string[], query: unknown) => Observable<unknown>;

describe('AdminQueuesService', () => {
  const get = vi.fn<Call>();
  const asked = () => get.mock.calls.map(([path]) => path.join('/'));

  async function start(...permissions: Permission[]): Promise<AdminQueuesService> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        AdminQueuesService,
        {
          provide: ApiService,
          useValue: { get, post: () => of(loginAs({ ...productManager, permissions })) },
        },
      ],
    });
    await TestBed.inject(SessionService).login({ email: 'a@example.com', password: 'Passw0rd1' });
    const queues = TestBed.inject(AdminQueuesService);
    await vi.waitFor(() => expect(get).toHaveBeenCalled());
    await Promise.resolve();
    return queues;
  }

  beforeEach(() => get.mockReset().mockReturnValue(of({ items: [], totalCount: 4 })));
  afterEach(() => vi.useRealTimers());

  it('counts only what the employee may see', async () => {
    const queues = await start('dashboard.read', 'orders.read', 'inventory.read');

    expect(asked()).toEqual(['admin/inventory/low-stock', 'admin/orders']);
    expect(get).toHaveBeenLastCalledWith(['admin', 'orders'], {
      status: 'Pending',
      paymentMethod: 'CashOnDelivery',
      pageSize: 1,
    });
    expect(queues.counts()).toEqual({ inventory: 4, orders: 4 });
  });

  it('asks again after a while, and keeps the last count when that fails', async () => {
    const queues = await start('orders.read');
    document.dispatchEvent(new Event('visibilitychange'));
    expect(get).toHaveBeenCalledTimes(1);

    vi.useFakeTimers({ toFake: ['Date'], now: Date.now() + 31_000 });
    get.mockReturnValue(throwError(() => new ApiError(500, 'unexpected')));
    document.dispatchEvent(new Event('visibilitychange'));
    await Promise.resolve();

    expect(get).toHaveBeenCalledTimes(2);
    expect(queues.counts()).toEqual({ orders: 4 });
  });
});
