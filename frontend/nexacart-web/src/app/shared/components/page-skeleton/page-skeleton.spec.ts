import { TestBed } from '@angular/core/testing';
import { PageSkeleton } from './page-skeleton';

describe('PageSkeleton', () => {
  for (const shape of ['table', 'form', 'details', 'dashboard', 'comments', 'result'] as const) {
    it(`shows a ${shape} that screen readers only hear as loading`, async () => {
      const fixture = TestBed.createComponent(PageSkeleton);
      fixture.componentRef.setInput('shape', shape);
      await fixture.whenStable();

      const element = fixture.nativeElement as HTMLElement;
      const shown = element.querySelector(`.${shape}`)!;
      expect(shown.getAttribute('aria-hidden')).toBe('true');
      expect(shown.querySelectorAll('p-skeleton').length).toBeGreaterThan(0);
      expect(element.querySelector('[role=status]')!.textContent).toBe('Loading…');
    });
  }
});
