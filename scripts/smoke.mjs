import assert from 'node:assert/strict';

const baseUrl = process.env.SCHOOLCRM_URL ?? 'http://127.0.0.1:8080';

async function request(path, status = 200, options = {}) {
  const response = await fetch(new URL(path, baseUrl), { signal: AbortSignal.timeout(10_000), ...options });
  assert.equal(response.status, status, `${options.method ?? 'GET'} ${path}`);
  return response;
}

for (const path of ['/api/health/live', '/api/health/ready']) {
  const response = await request(path);
  assert.match(response.headers.get('content-type'), /application\/json/);
  assert.equal(response.headers.get('cache-control'), 'no-store');
  const body = await response.json();
  assert.equal(body.serviceStatus, 'healthy');
  if (path.endsWith('ready')) assert.equal(body.checks.postgresql, 'healthy');
  console.log(`PASS ${path}`);
}

for (const path of ['/api', '/api/does-not-exist']) {
  const response = await request(path, 404);
  assert.match(response.headers.get('content-type'), /application\/problem\+json/);
  assert.equal((await response.json()).status, 404);
  console.log(`PASS API 404 ${path}`);
}

const openApiExpected = process.env.SCHOOLCRM_OPENAPI !== 'false';
await request('/api/openapi/v1.json', openApiExpected ? 200 : 404);
console.log(`PASS OpenAPI (${openApiExpected ? 'Development' : 'Production'})`);

const csrfResponse = await request('/api/auth/csrf');
assert.match(csrfResponse.headers.get('cache-control'), /no-store/);
const csrf = await csrfResponse.json();
assert.equal(csrf.headerName, 'X-CSRF-TOKEN');
assert.ok(csrf.requestToken);
await request('/api/auth/me', 401);
await request('/api/users', 401);
await request('/api/classrooms', 401);
await request('/api/equipment', 401);
await request('/api/tickets', 401);
await request('/api/tickets/00000000-0000-0000-0000-000000000001', 401);
await request('/api/tickets/assignees', 401);
for (const kind of ['status', 'priority', 'assignee']) await request(`/api/tickets/00000000-0000-0000-0000-000000000001/${kind}`, 401, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: '{}' });
await request('/api/tickets', 401, { method: 'POST', headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ title: 'Проверка', description: 'Проверка', category: 'Other' }) });
await request('/api/equipment/00000000-0000-0000-0000-000000000001/maintenance', 401);
await request('/api/dashboard/admin', 401);
await request('/api/dashboard/manager', 401);
await request('/api/dashboard/teacher', 401);
await request('/api/dashboard/admin/work', 401);
await request('/api/dashboard/admin/history', 401);
await request('/api/auth/login', 400, {
  method: 'POST', headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({ userName: 'smoke-test', password: 'unused' }),
});
console.log('PASS anonymous auth endpoints and login CSRF rejection');

await request('/api/health/live', 405, { method: 'POST' });
console.log('PASS API 405');

for (const path of ['/', '/login', '/users', '/tickets', '/equipment', '/classrooms', '/tasks', '/unknown-page']) {
  const response = await request(path);
  assert.match(response.headers.get('content-type'), /text\/html/);
  const html = await response.text();
  assert.match(html, /<html lang="ru">/);
  assert.match(html, /id="root"/);
  if (path === '/') {
    const assets = [...html.matchAll(/(?:src|href)="(\/assets\/[^\"]+)"/g)].map(match => match[1]);
    assert.ok(assets.length >= 2, 'Local JS and CSS assets');
    for (const asset of assets) {
      const assetResponse = await request(asset);
      assert.ok((await assetResponse.arrayBuffer()).byteLength > 0);
    }
  }
  console.log(`PASS SPA fallback ${path}`);
}
