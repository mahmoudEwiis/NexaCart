import { ChangeDetectionStrategy, Component, effect } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { translatePrimeNG } from '../../../core/i18n/services/prime-texts';
import { controlOf } from '../../../testing/controls';
import { DateField } from './date-field';

@Component({
  selector: 'app-host',
  imports: [DateField],
  template: '<app-date-field name="from" label="inventory.from" [control]="day" />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class Host {
  readonly day = new FormControl('', { nonNullable: true });
}

describe('DateField', () => {
  let fixture: ComponentFixture<Host>;
  let page: HTMLElement;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.runInInjectionContext(translatePrimeNG);
    await TestBed.inject(I18nService).select('en');
    fixture = TestBed.createComponent(Host);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const day = () => fixture.componentInstance.day;
  const input = () => page.querySelector('input')!;

  it('gives the form a day that was written', async () => {
    controlOf(page, 'from')!.value = '2027-03-01';
    await fixture.whenStable();

    expect(day().value).toBe('2027-03-01');
    expect(day().dirty).toBe(true);
    // Somebody is still writing the year.
    controlOf(page, 'from')!.value = '203-03-01';
    await fixture.whenStable();
    expect(input().value).toBe('01/03/203');
  });

  it('shows the day of the form', async () => {
    day().setValue('2026-12-31');
    await fixture.whenStable();
    expect(input().value).toBe('31/12/2026');

    day().setValue('', { emitEvent: false });
    await fixture.whenStable();
    expect(input().value).toBe('');
    expect(day().dirty).toBe(false);
  });

  it('does not make the page set its form again', async () => {
    let runs = 0;
    const effects = TestBed.runInInjectionContext(() =>
      effect(() => {
        runs++;
        day().setValue('2027-01-01');
      }),
    );
    await fixture.whenStable();
    controlOf(page, 'from')!.value = '2027-03-01';
    await fixture.whenStable();

    expect(runs).toBe(1);
    expect(day().value).toBe('2027-03-01');
    effects.destroy();
  });

  it('has a calendar whose weeks start on Saturday', async () => {
    day().setValue('2027-01-01');
    await fixture.whenStable();
    const button = page.querySelector<HTMLElement>('button')!;
    expect(button.getAttribute('aria-label')).toContain('open the calendar');
    button.click();
    await fixture.whenStable();

    const calendar = document.querySelector('.p-datepicker-panel')!;
    // The name of the button is the year itself.
    expect(calendar.querySelector('.p-datepicker-select-year')?.hasAttribute('aria-label')).toBe(
      false,
    );
    expect(calendar.querySelector('th')?.textContent.trim()).toBe('Sat');
    [...calendar.querySelectorAll<HTMLElement>('td:not(.p-datepicker-other-month) span')]
      .find((cell) => cell.textContent.trim() === '15')!
      .click();
    await fixture.whenStable();
    expect(day().value).toBe('2027-01-15');
  });
});
