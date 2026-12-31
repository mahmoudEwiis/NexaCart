import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { map } from 'rxjs';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Finds products by name, description, brand or SKU, from every page of the store. */
@Component({
  selector: 'app-search-box',
  imports: [ButtonDirective, InputText],
  templateUrl: './search-box.html',
  styleUrl: './search-box.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SearchBox {
  private readonly router = inject(Router);
  protected readonly t = inject(I18nService).t;

  protected readonly current = toSignal(
    inject(ActivatedRoute).queryParamMap.pipe(map((query) => query.get('search') ?? '')),
    { requireSync: true },
  );

  /** Starts over in the whole store, without the filters of the last list. */
  protected find(text: string): void {
    void this.router.navigate(['/products'], { queryParams: { search: text.trim() || null } });
  }
}
