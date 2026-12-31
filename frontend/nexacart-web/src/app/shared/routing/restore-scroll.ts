import { ViewportScroller } from '@angular/common';
import { Injector, afterNextRender, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, Scroll } from '@angular/router';
import { filter } from 'rxjs';

/**
 * Going back returns to the same place on the page. The router does that before the content is loaded, when the page is
 * still too short, so this does it again afterwards. Call it in a constructor.
 */
export function restoreScroll(loaded: () => boolean): void {
  const scroller = inject(ViewportScroller);
  const injector = inject(Injector);
  const place = signal<[number, number] | null>(null);

  inject(Router)
    .events.pipe(
      filter((event) => event instanceof Scroll),
      takeUntilDestroyed(),
    )
    .subscribe((event) => place.set(event.position));

  effect(() => {
    const position = place();
    if (position && loaded()) {
      place.set(null);
      afterNextRender({ read: () => scroller.scrollToPosition(position) }, { injector });
    }
  });
}
