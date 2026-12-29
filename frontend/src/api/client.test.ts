import { afterEach, describe, expect, it, vi } from 'vitest';
import { deleteLink, getClientPrincipal, getLinks } from './client';

function respondWith(body: string, status = 200) {
  const fetchMock = vi.fn().mockResolvedValue(new Response(body, { status }));
  vi.stubGlobal('fetch', fetchMock);
  return fetchMock;
}

afterEach(() => {
  vi.unstubAllGlobals();
});

describe('getLinks', () => {
  it('accepts camelCase and PascalCase payloads', async () => {
    respondWith(
      JSON.stringify([
        { partitionKey: 'a', rowKey: 'x.com', url: 'https://a.test', timestamp: '2026-01-01' },
        { PartitionKey: 'b', RowKey: 'y.com', Url: 'https://b.test' },
      ]),
    );

    await expect(getLinks()).resolves.toEqual([
      { partitionKey: 'a', rowKey: 'x.com', url: 'https://a.test', timestamp: '2026-01-01' },
      { partitionKey: 'b', rowKey: 'y.com', url: 'https://b.test', timestamp: undefined },
    ]);
  });

  it.each([
    [401, 'ignored', 'Your session has expired. Please sign in again.'],
    [409, 'Already taken.', 'Already taken.'],
    [500, '{"message":"Broken"}', 'Broken'],
    [502, 'x'.repeat(301), 'The server responded with 502.'],
  ])('reports a %i response', async (status, body, message) => {
    respondWith(body, status);

    await expect(getLinks()).rejects.toMatchObject({ status, message });
  });

  it('reports a network failure with status 0', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('offline')));

    await expect(getLinks()).rejects.toMatchObject({ status: 0 });
  });
});

describe('deleteLink', () => {
  it('encodes both keys in the path', async () => {
    const fetchMock = respondWith('');

    await deleteLink({ partitionKey: 'a/b', rowKey: 'x y', url: '' });

    expect(fetchMock).toHaveBeenCalledWith('/api/Links/a%2Fb/x%20y', expect.objectContaining({ method: 'DELETE' }));
  });
});

describe('getClientPrincipal', () => {
  it('treats a non-JSON response as anonymous', async () => {
    respondWith('<html></html>');

    await expect(getClientPrincipal()).resolves.toBeNull();
  });
});
