import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { errorKey } from '../../../core/api/models/api-error';
import { ApiService } from '../../../core/api/services/api.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Tells the store's staff which version of the server they work with, or that it can't be reached. */
@Component({
  selector: 'app-api-status',
  templateUrl: './api-status.html',
  styleUrl: './api-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ApiStatus {
  private readonly api = inject(ApiService);
  protected readonly t = inject(I18nService).t;
  protected readonly errorKey = errorKey;

  protected readonly status = rxResource({
    stream: () => this.api.get<{ name: string; version: string }>(['status']),
  });
}
