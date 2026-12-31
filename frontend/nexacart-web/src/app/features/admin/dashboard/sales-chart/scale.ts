export interface Scale {
  readonly low: number;
  readonly high: number;
  /** Round numbers from the lowest to the highest. */
  readonly ticks: readonly number[];
}

/** The axis for these values. It always includes zero, so the height of a bar tells the truth. */
export function scaleOf(values: readonly number[]): Scale {
  const lowest = Math.min(0, ...values);
  const highest = Math.max(0, ...values);
  const rough = (highest - lowest) / 3 || 1;
  const power = 10 ** Math.floor(Math.log10(rough));
  const step = [1, 2, 5, 10].map((factor) => factor * power).find((size) => size >= rough)!;

  const first = Math.floor(lowest / step);
  // Without any money there is still something to draw.
  const last = Math.max(first + 1, Math.ceil(highest / step));
  const ticks = Array.from({ length: last - first + 1 }, (_, index) => (first + index) * step);
  return { low: ticks[0], high: ticks[ticks.length - 1], ticks };
}
