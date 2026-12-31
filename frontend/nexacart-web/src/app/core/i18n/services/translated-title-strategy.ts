import { DestroyRef, Injectable, effect, inject, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { TranslationKey } from '../models/translation.models';
import { I18nService } from './i18n.service';

/** Reads signals, so it follows the page. Null while the page is loading. */
type PageText = () => string | null;

/** Treats route titles as translation keys and keeps the page title in the current language. */
@Injectable({ providedIn: 'root' })
export class TranslatedTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly meta = inject(Meta);
  private readonly i18n = inject(I18nService);
  private readonly key = signal<TranslationKey>('app.name');
  private readonly own = signal<{ title: PageText; description?: PageText } | null>(null);

  constructor() {
    super();
    effect(() => {
      const page = this.own()?.title() ?? this.i18n.t(this.key());
      const app = this.i18n.t('app.name');
      this.title.setTitle(page === app ? app : `${page} · ${app}`);
    });
    effect(() => {
      const content = this.own()?.description?.();
      if (content) {
        this.meta.updateTag({ name: 'description', content });
      } else {
        this.meta.removeTag('name="description"');
      }
    });
  }

  /** For a page about one item, such as a product. Lasts as long as the component that calls it in its constructor. */
  describePage(title: PageText, description?: PageText): void {
    const own = { title, description };
    this.own.set(own);
    // The next page may already have set its own.
    inject(DestroyRef).onDestroy(() =>
      this.own.update((current) => (current === own ? null : current)),
    );
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.key.set((this.buildTitle(snapshot) as TranslationKey | undefined) ?? 'app.name');
  }
}
