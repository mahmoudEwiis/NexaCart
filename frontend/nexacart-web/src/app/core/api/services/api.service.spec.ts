import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { apiErrorInterceptor } from '../interceptors/api-error.interceptor';
import { ApiError, errorKey } from '../models/api-error';
import { ApiService } from './api.service';

describe('ApiService', () => {
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiErrorInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('returns the data of the answer', async () => {
    const result = firstValueFrom(api.get<{ version: string }>(['status']));

    http
      .expectOne('/api/v1/status')
      .flush({ success: true, message: 'OK', data: { version: '0.1.0' } });

    expect(await result).toEqual({ version: '0.1.0' });
  });

  it('encodes the path and leaves out empty parameters', () => {
    api
      .get(['products', 'slug', 'a/b'], { page: 2, search: undefined, brand: null, inStock: false })
      .subscribe();

    http
      .expectOne('/api/v1/products/slug/a%2Fb?page=2&inStock=false')
      .flush({ success: true, message: '', data: null });
  });

  it('uploads a file in a form', () => {
    const file = new File(['x'], 'logo.png', { type: 'image/png' });
    api.upload('PUT', ['admin', 'brands', 7, 'logo'], file).subscribe();

    const { request } = http.expectOne('/api/v1/admin/brands/7/logo');
    expect(request.method).toBe('PUT');
    expect((request.body as FormData).get('file')).toEqual(file);
  });

  it('downloads a file with its name', async () => {
    const result = firstValueFrom(
      api.download(['admin', 'reports', 'sales', 'excel'], { page: 1 }),
    );

    const content = new Blob(['x']);
    http.expectOne('/api/v1/admin/reports/sales/excel?page=1').flush(content, {
      headers: {
        'Content-Disposition':
          "attachment; filename=sales-2027-01-01.xlsx; filename*=UTF-8''sales-2027-01-01.xlsx",
      },
    });

    expect(await result).toEqual({ content, name: 'sales-2027-01-01.xlsx' });
  });

  it.each([
    ['{"code":"forbidden"}', 'forbidden'],
    ['<html>', 'unexpected_error'],
  ])('reads why there is no file: %s', async (answer, code) => {
    const result = firstValueFrom(api.download(['report'])).catch((error: unknown) => error);

    http
      .expectOne('/api/v1/report')
      .flush(new Blob([answer]), { status: 403, statusText: 'Forbidden' });

    expect(await result).toMatchObject({ name: 'ApiError', status: 403, code });
  });

  it('accepts an answer without a body', async () => {
    const result = firstValueFrom(api.delete(['products', 7]));

    http.expectOne('/api/v1/products/7').flush(null, { status: 204, statusText: 'No Content' });

    expect(await result).toBeUndefined();
  });

  async function failure(body: unknown, status: number): Promise<ApiError> {
    const result = firstValueFrom(api.post(['orders'])).catch((error: unknown) => error);
    http.expectOne('/api/v1/orders').flush(body as object, { status, statusText: 'Failed' });
    return (await result) as ApiError;
  }

  it('turns a problem response into an ApiError', async () => {
    const fields = [{ field: 'fullName', code: 'not_empty', message: 'Required' }];

    const error = await failure({ code: 'validation_failed', errors: fields, traceId: 'abc' }, 400);

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 400, code: 'validation_failed', fields, traceId: 'abc' });
    expect(errorKey(error)).toBe('error.validation_failed');
  });

  it('explains a server that is down', async () => {
    expect(errorKey(await failure('<html>Bad gateway</html>', 502))).toBe('error.network_error');
    expect(errorKey(await failure('', 500))).toBe('error.network_error');
  });

  it('keeps the code of an error inside the API', async () => {
    const error = await failure({ code: 'unexpected_error' }, 500);

    expect(errorKey(error)).toBe('error.unexpected_error');
  });

  it('falls back to the general text for unknown failures', async () => {
    expect(errorKey(await failure({ code: 'something_new' }, 409))).toBe('error.unexpected_error');
    expect(errorKey(new Error('bug'))).toBe('error.unexpected_error');
  });
});
