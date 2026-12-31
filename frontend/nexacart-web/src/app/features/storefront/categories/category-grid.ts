import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StoreCategory } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Categories as cards, optionally with links to what is below them. */
@Component({
  selector: 'app-category-grid',
  imports: [RouterLink],
  template: `
    <ul class="grid">
      @for (category of categories(); track category.id) {
        <li>
          <a class="main" [routerLink]="['/categories', category.slug]">
            <span class="media">
              @if (category.image; as image) {
                <img [src]="image.smallUrl" alt="" loading="lazy" />
              } @else {
                <i class="pi pi-th-large" aria-hidden="true"></i>
              }
            </span>
            <bdi>{{ i18n.nameOf(category) }}</bdi>
          </a>
          @if (detailed() && category.children.length > 0) {
            <ul class="children">
              @for (child of category.children; track child.id) {
                <li>
                  <a [routerLink]="['/categories', child.slug]">
                    <bdi>{{ i18n.nameOf(child) }}</bdi>
                  </a>
                </li>
              }
            </ul>
          }
        </li>
      }
    </ul>
  `,
  styles: `
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(100%, 9.5rem), 1fr));
      gap: 1rem;

      > li {
        overflow: hidden;
        border: 1px solid var(--line);
        border-radius: var(--radius);
        background: var(--surface);
        overflow-wrap: anywhere;
      }
    }

    a {
      &:hover {
        color: var(--brand);
      }

      /* The cards cut off what is outside. */
      &:focus-visible {
        outline-offset: -3px;
      }
    }

    .main {
      display: grid;
      gap: 0.75rem;
      padding-block-end: 0.75rem;
      border-radius: var(--radius);
      font-weight: 600;

      > bdi {
        padding-inline: 0.875rem;
      }
    }

    .media {
      display: grid;
      place-items: center;
      aspect-ratio: 4 / 3;
      background: var(--brand-soft);
      color: var(--brand);

      img {
        inline-size: 100%;
        block-size: 100%;
        min-block-size: 0;
        object-fit: cover;
      }

      .pi {
        font-size: 1.75rem;
      }
    }

    .children {
      padding: 0 0.875rem 0.75rem;

      a {
        display: block;
        padding-block: 0.375rem;
        color: var(--ink-soft);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CategoryGrid {
  protected readonly i18n = inject(I18nService);

  readonly categories = input.required<readonly StoreCategory[]>();
  readonly detailed = input(false);
}
