import { describe, expect, it } from 'vitest';
import {
  SHORT_KEY_PATTERN,
  buildShortLink,
  formatTimestamp,
  generateShortKey,
  safeExternalUrl,
  withScheme,
} from './url';

describe('safeExternalUrl', () => {
  it('accepts http(s) URLs', () => {
    expect(safeExternalUrl('http://example.com')).toBe('http://example.com/');
    expect(safeExternalUrl('https://example.com/a?b=1')).toBe('https://example.com/a?b=1');
  });

  it.each(['javascript:alert(1)', 'data:text/html,x', 'example.com', '', null, undefined])(
    'rejects %s',
    (value) => {
      expect(safeExternalUrl(value)).toBeNull();
    },
  );
});

describe('withScheme', () => {
  it('adds https only when no scheme is present', () => {
    expect(withScheme('  example.com/docs ')).toBe('https://example.com/docs');
    expect(withScheme('http://example.com')).toBe('http://example.com');
    expect(withScheme('javascript:alert(1)')).toBe('javascript:alert(1)');
    expect(withScheme('   ')).toBe('');
  });
});

describe('buildShortLink', () => {
  it('encodes the key into a single path segment', () => {
    expect(buildShortLink('example.com', 'a/b c')).toBe('https://example.com/a%2Fb%20c');
  });

  it('returns an empty string for missing or invalid input', () => {
    expect(buildShortLink('', 'docs')).toBe('');
    expect(buildShortLink('example.com', '')).toBe('');
    expect(buildShortLink('bad domain', 'docs')).toBe('');
  });
});

describe('generateShortKey', () => {
  it('produces a URL-safe key of the requested length', () => {
    const key = generateShortKey(32);

    expect(key).toHaveLength(32);
    expect(key).toMatch(SHORT_KEY_PATTERN);
  });
});

describe('formatTimestamp', () => {
  it('falls back to a dash for missing or unparsable values', () => {
    expect(formatTimestamp(undefined)).toBe('—');
    expect(formatTimestamp('nonsense')).toBe('—');
  });
});
