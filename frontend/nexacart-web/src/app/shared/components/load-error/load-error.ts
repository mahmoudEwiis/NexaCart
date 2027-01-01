import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { Message } from 'primeng/message';

/** Takes the place of content that couldn't be loaded. */
@Component({
  selector: 'app-load-error',
  imports: [ButtonDirective, Message],
  templateUrl: './load-error.html',
  styleUrl: './load-error.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoadError {
  protected readonly t = inject(I18nService).t;
  protected readonly errorKey = errorKey;

  readonly error = input.required<unknown>();
  readonly retry = output();
}
