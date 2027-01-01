import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { App } from './app';

@Component({ template: '<h1>First page</h1>' })
class FirstPage {}

describe('App', () => {
  afterEach(() => document.getElementById('starting')?.remove());

  it('takes away the page from index.html when the first real one is there', async () => {
    const starting = document.createElement('div');
    starting.id = 'starting';
    document.body.append(starting);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([{ path: '', component: FirstPage }])],
    }).compileComponents();
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    expect(starting.isConnected).toBe(true);

    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('First page');
    expect(starting.isConnected).toBe(false);
  });
});
