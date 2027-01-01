import { Injectable, inject } from '@angular/core';
import { ToastService } from '../../../core/toast/toast.service';

/** Copies short texts, and says whether it worked. */
@Injectable({ providedIn: 'root' })
export class CopyService {
  private readonly toast = inject(ToastService);

  async copy(text: string): Promise<boolean> {
    try {
      // Missing without https, and browsers may refuse it.
      await navigator.clipboard.writeText(text);
    } catch {
      this.toast.error('form.copyFailed');
      return false;
    }
    this.toast.success('form.copied', { text });
    return true;
  }
}
