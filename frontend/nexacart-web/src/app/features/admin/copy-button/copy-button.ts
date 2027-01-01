import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { CopyService } from './copy.service';

/** In milliseconds. */
const DONE = 2000;

/** Copies a short text, such as a code. */
@Component({
  selector: 'app-copy-button',
  imports: [ButtonDirective],
  templateUrl: './copy-button.html',
  styleUrl: './copy-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CopyButton {
  private readonly service = inject(CopyService);
  protected readonly t = inject(I18nService).t;

  readonly text = input.required<string>();

  protected readonly done = signal(false);
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected async copy(): Promise<void> {
    clearTimeout(this.timer);
    this.done.set(await this.service.copy(this.text()));
    this.timer = setTimeout(() => this.done.set(false), DONE);
  }
}
