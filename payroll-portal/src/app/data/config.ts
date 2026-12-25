// What differs from one installation to the next (Week 14). It is NOT built
// into the program: config.json lies beside it, and the portal reads it when
// it starts. The same build runs on a laptop, in the test office and in
// production. Everybody can read this file: never put a secret in it.
export interface PortalConfig {
  readonly apiUrl: string;
}

// JSON comes from outside: look at it before you trust it
export function readConfig(json: unknown): PortalConfig {
  const apiUrl = (json as Partial<PortalConfig> | null)?.apiUrl;
  if (typeof apiUrl !== 'string' || !isApiAddress(apiUrl)) {
    throw new Error('config.json needs an apiUrl such as ' +
      '"https://api.example.com/api"');
  }
  return { apiUrl };
}

// '/api' (our own address), or https://.../api; http only on this computer.
// No / at the end: we write `${apiUrl}/runs`.
function isApiAddress(text: string): boolean {
  if (text.endsWith('/')) {
    return false;
  }
  if (text.startsWith('/') && !text.startsWith('//')) {
    return true;
  }
  if (!URL.canParse(text)) {
    return false;
  }
  const { protocol, hostname } = new URL(text);
  return protocol === 'https:'
    || (protocol === 'http:' && ['localhost', '127.0.0.1'].includes(hostname));
}

// fetch, not HttpClient: this runs BEFORE Angular
export async function loadConfig(): Promise<PortalConfig> {
  const answer = await fetch('config.json', { cache: 'no-store' });
  if (!answer.ok) {
    throw new Error(`config.json: the server answered ${answer.status}`);
  }
  return readConfig(await answer.json());
}
