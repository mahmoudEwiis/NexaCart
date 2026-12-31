import { safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it.each(['/', '/account/profile?tab=1', '/admin'])('accepts %s', (url) =>
    expect(safeReturnUrl(url)).toBe(url),
  );

  it.each(['//evil.example', '/\\evil.example', 'https://evil.example', 'javascript:alert(1)', ''])(
    'rejects "%s"',
    (url) => expect(safeReturnUrl(url)).toBeNull(),
  );
});
