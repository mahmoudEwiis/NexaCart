import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';

export interface Breadcrumb {
  readonly label: string;
  readonly path: string;
}

/** Where the page is in the store. The last one is the page itself. */
@Component({
  selector: 'app-breadcrumbs',
  imports: [RouterLink],
  template: `
    <nav [attr.aria-label]="t('breadcrumbs.label')">
      <ol>
        @for (item of items(); track item.path) {
          <li>
            <a [routerLink]="item.path" [attr.aria-current]="$last ? 'page' : null">
              <bdi>{{ item.label }}</bdi>
            </a>
          </li>
        }
      </ol>
    </nav>
  `,
  styles: `
    ol {
      display: flex;
      flex-wrap: wrap;
      gap: 0.25rem 0.5rem;
      margin: 0;
      padding: 0;
      list-style: none;
      font-size: 0.9375rem;
    }

    li {
      overflow-wrap: anywhere;
    }

    /* The empty text after the slash hides it from screen readers. */
    li + li::before {
      content: '/' / '';
      margin-inline-end: 0.5rem;
      color: var(--ink-soft);
    }

    a {
      padding-block: 0.25rem;
      color: var(--ink-soft);
      text-decoration: underline;
      text-underline-offset: 0.2em;

      &:hover {
        color: var(--brand);
      }

      &[aria-current] {
        color: var(--ink);
        font-weight: 500;
        text-decoration: none;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Breadcrumbs {
  protected readonly t = inject(I18nService).t;
  readonly items = input.required<readonly Breadcrumb[]>();
}
