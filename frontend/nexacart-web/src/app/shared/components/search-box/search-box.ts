import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { map } from 'rxjs';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Finds products by name, description, brand or SKU, from every page of the store. */
@Component({
  selector: 'app-search-box',
  template: `
    <search>
      <form (submit)="$event.preventDefault(); find(box.value)">
        <input
          #box
          type="search"
          name="search"
          enterkeyhint="search"
          autocomplete="off"
          dir="auto"
          maxlength="200"
          [value]="current()"
          [attr.aria-label]="t('search.label')"
          [placeholder]="t('search.label')"
        />
        <button type="submit" class="icon-button" [attr.aria-label]="t('search.submit')">
          <i class="pi pi-search" aria-hidden="true"></i>
        </button>
      </form>
    </search>
  `,
  styles: `
    form {
      display: flex;
      border: 1px solid var(--line-strong);
      border-radius: var(--radius);
      background: var(--surface);

      &:has(input:focus-visible) {
        outline: 3px solid var(--brand);
        outline-offset: 1px;
      }
    }

    input {
      flex: 1;
      min-inline-size: 0;
      padding-inline: 0.875rem 0.25rem;
      border: 0;
      outline: none;
      background: transparent;
      color: inherit;
      font: inherit;
    }

    :host-context([dir='rtl']) input {
      text-align: right;
    }
  `,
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
