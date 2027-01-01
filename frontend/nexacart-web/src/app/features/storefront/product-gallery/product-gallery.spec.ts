import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ProductGallery } from './product-gallery';

const image = (id: string, isPrimary = false) => ({
  id,
  image: { url: `/uploads/${id}.webp`, smallUrl: `/uploads/${id}-small.webp` },
  isPrimary,
});

describe('ProductGallery', () => {
  let fixture: ComponentFixture<ProductGallery>;
  let page: HTMLElement;

  beforeEach(async () => {
    fixture = TestBed.createComponent(ProductGallery);
    fixture.componentRef.setInput('images', [image('1', true), image('2')]);
    fixture.componentRef.setInput('alt', 'Speaker');
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    vi.spyOn(stage(), 'getBoundingClientRect').mockReturnValue(new DOMRect(100, 0, 400, 400));
  });

  const stage = () => page.querySelector<HTMLElement>('.main')!;
  const zoomButton = () => page.querySelector<HTMLButtonElement>('.zoom')!;
  const zoomed = () => stage().classList.contains('zoomed');
  const point = () => ['--x', '--y'].map((name) => stage().style.getPropertyValue(name));

  async function send(type: string, pointerType: string, clientX: number, clientY: number) {
    stage()
      .querySelector('img')!
      .dispatchEvent(new PointerEvent(type, { bubbles: true, pointerType, clientX, clientY }));
    await fixture.whenStable();
  }

  async function key(name: string): Promise<void> {
    zoomButton().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true }));
    await fixture.whenStable();
  }

  it('grows around the mouse, until it leaves', async () => {
    await send('pointermove', 'mouse', 200, 300);
    expect(zoomed()).toBe(true);
    expect(point()).toEqual(['25%', '75%']);

    stage().dispatchEvent(new PointerEvent('pointerleave', { pointerType: 'mouse' }));
    await fixture.whenStable();
    expect(zoomed()).toBe(false);
  });

  it('grows with a tap, follows the finger, and shrinks with another tap', async () => {
    await send('pointerdown', 'touch', 300, 200);
    await send('pointerup', 'touch', 300, 200);
    expect(zoomed()).toBe(true);
    expect(point()).toEqual(['50%', '50%']);

    // Pulling to the left shows more of the right side.
    await send('pointerdown', 'touch', 300, 200);
    await send('pointermove', 'touch', 180, 200);
    await send('pointerup', 'touch', 180, 200);
    expect(zoomed()).toBe(true);
    expect(point()).toEqual(['70%', '50%']);

    await send('pointerdown', 'touch', 300, 200);
    await send('pointerup', 'touch', 302, 200);
    expect(zoomed()).toBe(false);
  });

  it('does not grow when a finger only scrolls the page', async () => {
    await send('pointerdown', 'touch', 300, 200);
    await send('pointermove', 'touch', 300, 260);
    await send('pointerup', 'touch', 300, 260);
    expect(zoomed()).toBe(false);
  });

  it('works with the keyboard, and never leaves the image', async () => {
    zoomButton().click();
    await fixture.whenStable();
    expect(zoomButton().getAttribute('aria-pressed')).toBe('true');

    await key('ArrowRight');
    expect(point()).toEqual(['70%', '50%']);
    for (let i = 0; i < 4; i++) {
      await key('ArrowUp');
    }
    expect(point()).toEqual(['70%', '0%']);

    await key('Escape');
    expect(zoomed()).toBe(false);
  });

  it('shows another image at its normal size', async () => {
    zoomButton().click();
    await fixture.whenStable();
    page.querySelectorAll<HTMLButtonElement>('li button')[1].click();
    await fixture.whenStable();

    expect(stage().querySelector('img')!.getAttribute('src')).toBe('/uploads/2.webp');
    expect(zoomed()).toBe(false);
  });
});
