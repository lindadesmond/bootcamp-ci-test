// tools/serve.mjs - a small web server for the BUILT portal (Week 14), to
// try on your own computer what production does: the portal on one address,
// the API on another. Given to you; Week 18 uses a real server.
//   npx ng build
//   node tools/serve.mjs                   port 4300, the API on 5207
//   node tools/serve.mjs 4300 http://localhost:5207/api
import { createReadStream, existsSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';

const port = Number(process.argv[2] ?? 4300);
const apiUrl = process.argv[3] ?? 'http://localhost:5207/api';
const root = fileURLToPath(
  new URL('../dist/payroll-portal/browser/', import.meta.url));
const TYPES = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript',
  '.css': 'text/css', '.json': 'application/json', '.ico': 'image/x-icon',
};
// Scripts: only our own files. Styles: Angular writes each component's into
// the page. Questions: only to ourselves and to the API.
const apiOrigin = apiUrl.startsWith('/') ? '' : ` ${new URL(apiUrl).origin}`;
const HEADERS = {
  'Content-Security-Policy': "default-src 'self'; script-src 'self'; " +
    `style-src 'self' 'unsafe-inline'; connect-src 'self'${apiOrigin}; ` +
    "object-src 'none'; base-uri 'self'; form-action 'self'; " +
    "frame-ancestors 'none'",
  'X-Content-Type-Options': 'nosniff',
  'Referrer-Policy': 'strict-origin-when-cross-origin',
};

if (!existsSync(join(root, 'index.html'))) {
  console.error('Nothing to serve yet: run  npx ng build  first.');
  process.exit(1);
}
createServer((request, response) => {
  const path = decodeURIComponent(new URL(request.url, 'http://x').pathname);
  // This installation's settings: made here, not in the build
  if (path === '/config.json') {
    response.writeHead(200, {
      ...HEADERS, 'Content-Type': TYPES['.json'], 'Cache-Control': 'no-store',
    });
    response.end(JSON.stringify({ apiUrl }));
    return;
  }
  const file = join(root, normalize(path));
  const found = file.startsWith(root) && existsSync(file)
    && statSync(file).isFile();
  // /runs/2027-03 is no file: the router in the browser knows it, so give
  // index.html. A file that is missing (main-ABC.js) stays a 404.
  if (!found && extname(path) !== '') {
    response.writeHead(404, HEADERS).end();
    return;
  }
  const send = found ? file : join(root, 'index.html');
  response.writeHead(200, {
    ...HEADERS,
    'Content-Type': TYPES[extname(send)] ?? 'application/octet-stream',
    // main-ABC.js never changes: another version has another name
    'Cache-Control': /-[\w-]{8}\.(js|css)$/.test(send)
      ? 'public, max-age=31536000, immutable' : 'no-cache',
  });
  createReadStream(send).pipe(response);
}).listen(port, 'localhost', () =>
  console.log(`The portal: http://localhost:${port}   its API: ${apiUrl}`));
