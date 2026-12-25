import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { TimeoutError } from 'rxjs';
import { loadConfig, readConfig } from './config';
import { explain, referenceOf } from './problem';

// Monday: where is the API, and what went wrong?

describe('config.json', () => {
  it('gives the address of the API', () => {
    for (const apiUrl of ['/api', 'https://api.example.com/api',
      'http://localhost:5207/api']) {
      expect(readConfig({ apiUrl })).toEqual({ apiUrl });
    }
  });

  it('is refused when it would go wrong later', () => {
    for (const apiUrl of ['', 'api.example.com', '/api/', 5207, undefined,
      'http://api.example.com/api', '//api.example.com', 'javascript:x']) {
      expect(() => readConfig({ apiUrl }), String(apiUrl)).toThrow('apiUrl');
    }
    expect(() => readConfig(null)).toThrow('apiUrl');
  });

  it('is read again each time, and a 404 is an error', async () => {
    const fetch = vi.spyOn(globalThis, 'fetch');
    try {
      fetch.mockResolvedValueOnce(
        new Response('{"apiUrl":"https://api.example.com/api"}'));
      expect(await loadConfig())
        .toEqual({ apiUrl: 'https://api.example.com/api' });
      expect(fetch.mock.calls[0])
        .toEqual(['config.json', { cache: 'no-store' }]);
      fetch.mockResolvedValueOnce(new Response('', { status: 404 }));
      await expect(loadConfig()).rejects.toThrow('404');
    } finally {
      fetch.mockRestore();
    }
  });
});

const failed = (status: number, error: unknown = null, id?: string) =>
  new HttpErrorResponse({
    status, error,
    headers: new HttpHeaders(id ? { 'X-Correlation-Id': id } : {}),
  });

describe('explain: a sentence for each kind of failure', () => {
  it('no answer, or an answer that takes too long', () => {
    expect(explain(failed(0))).toContain('Check your connection');
    expect(explain(new TimeoutError())).toContain('takes too long');
  });

  it('an answer that is not JSON', () => {
    expect(explain(failed(200, { text: '<!doctype html>' })))
      .toContain('not an answer of the payroll');
  });

  it('our own sentence, when the API has a code', () => {
    expect(explain(failed(409, { title: 'March is paid', code: 'run.paid' })))
      .toBe('March is paid');
  });

  it('too many, not available, broken: three different things', () => {
    const said = [429, 503, 500].map((status) => explain(failed(status)));
    expect(said[0]).toContain('Too many');
    expect(said[1]).toContain('not available');
    expect(new Set(said).size).toBe(3);
  });
});

describe('referenceOf: a number for the IT desk', () => {
  const ID = '5f3c2a10d4e84c7b9a7e1f6b2c3d4e5f';

  it('is the correlation id, short, from the header or the body', () => {
    expect(referenceOf(failed(500, null, ID))).toBe('5f3c2a10');
    expect(referenceOf(failed(500, { correlationId: ID }))).toBe('5f3c2a10');
  });

  it('only when WE failed', () => {
    expect(referenceOf(failed(404, null, ID))).toBeNull();
    expect(referenceOf(failed(0))).toBeNull();
    expect(referenceOf(new TypeError('x'))).toBeNull();
  });
});
