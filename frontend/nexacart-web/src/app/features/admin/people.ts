/** Behind letters and icons. All are light enough for dark text. */
const TINTS = ['#dfe6ff', '#ffd9cc', '#dff3ea', '#fff0cc', '#ece3ff'] as const;

interface Person {
  readonly id: string;
  readonly fullName: string;
}

/** Stands for a picture, which accounts don't have. */
export function letterOf({ fullName }: Person): string {
  return [...fullName.trim()][0]?.toUpperCase() ?? '';
}

/** The same person always has the same color. */
export function tintOf({ id }: Person): string {
  return tintAt(id.charCodeAt(0));
}

/** The colors in turn. */
export function tintAt(index: number): string {
  return TINTS[index % TINTS.length];
}
