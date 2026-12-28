import { spawn, spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

function arg(name, fallback = '') {
  const idx = process.argv.indexOf(`--${name}`)
  return idx >= 0 && idx + 1 < process.argv.length ? process.argv[idx + 1] : fallback
}

const root = path.resolve(arg('root'))
const workDir = path.resolve(arg('work-dir'))
const managementDll = path.resolve(arg('management-dll'))
const sandboxRoot = path.resolve(arg('sandbox-root'))
const port = Number(arg('port', '5293'))
const base = `http://127.0.0.1:${port}`
const sdkModule = pathToFileURL(path.resolve(arg('sdk-module'))).href
const { TaraLinkClient, TaraLinkApiError } = await import(sdkModule)

fs.mkdirSync(workDir, { recursive: true })
const checks = []
function check(name, condition, detail) {
  checks.push({ name, passed: Boolean(condition), detail })
  if (!condition) { console.error(`[FAIL] ${name}: ${detail ?? ''}`); throw new Error(`SDK lab failed: ${name}`) }
  console.log(`[PASS] ${name}`)
}
function sleep(ms) { return new Promise(r => setTimeout(r, ms)) }

let child
try {
  const env = {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    TARA_SANDBOX_ROOT: sandboxRoot,
    Tara__UseInMemoryDatabase: 'true',
    Tara__InMemoryDatabaseName: `rc-sdk-lab-${Date.now()}`,
    Tara__Pilot__SeedDefaults: 'false',
    Tara__Integrations__RabbitMq__Enabled: 'false',
    Tara__Link__Enabled: 'true',
    Tara__Link__PublicScheme: 'https',
    Tara__Link__ApiRateLimit__Enabled: 'false',
    Tara__Link__Analytics__Enabled: 'true',
    Tara__Link__Jobs__WorkerEnabled: 'false',
    Tara__Link__Enterprise__Enabled: 'true',
    Tara__Link__Enterprise__PoliciesEnabled: 'true',
    Tara__Link__Enterprise__ApiConsumersEnabled: 'true',
    Tara__Link__Enterprise__WebhooksEnabled: 'true',
    Tara__Link__Enterprise__CampaignsEnabled: 'true',
    Tara__Link__Enterprise__ConversionsEnabled: 'true',
    Tara__Link__Enterprise__NotificationsEnabled: 'true',
    Tara__Link__Enterprise__ScheduledReportsEnabled: 'true',
    Tara__Link__Enterprise__DashboardEnabled: 'true',
    Tara__Link__Enterprise__AutomationEnabled: 'false',
    Tara__Link__Webhooks__SecretEncryptionKey: 'rc-lab-only-webhook-secret-key-32chars!!',
    Tara__Link__Webhooks__WorkerIntervalSeconds: '60',
    Tara__Link__Notifications__WorkerIntervalSeconds: '60',
    Tara__Link__ScheduledReports__WorkerIntervalSeconds: '60',
    Tara__Link__Health__ProbeWorkerEnabled: 'false',
    Tara__Jwt__Issuer: 'TARA',
    Tara__Jwt__Audience: 'TARA.Console',
    Tara__Jwt__SigningKey: 'dev-only-signing-key-change-in-production-min-32-chars!!',
    Tara__DevAuth__Users__0__Username: 'admin@tara.local',
    Tara__DevAuth__Users__0__Password: 'Admin123!',
    Tara__DevAuth__Users__0__Role: 'Admin',
    Tara__DevAuth__Users__0__DisplayName: 'TARA Admin',
  }
  const log = fs.openSync(path.join(workDir, 'api-sdk.log'), 'a')
  child = spawn('dotnet', [managementDll, '--urls', base], { cwd: root, env, stdio: ['ignore', log, log], windowsHide: true })
  const deadline = Date.now() + 60_000
  let live = false
  while (Date.now() < deadline) {
    try { if ((await fetch(`${base}/health/live`)).ok) { live = true; break } } catch { }
    await sleep(400)
  }
  if (!live) throw new Error('Management API did not become live for SDK lab')

  async function adminCall(pathname, { method = 'GET', token, body } = {}) {
    const res = await fetch(`${base}${pathname}`, {
      method,
      headers: { ...(token ? { authorization: `Bearer ${token}` } : {}), ...(body ? { 'content-type': 'application/json' } : {}) },
      body: body ? JSON.stringify(body) : undefined,
    })
    const text = await res.text()
    let json; try { json = JSON.parse(text) } catch { }
    return { status: res.status, json, text }
  }
  const login = await adminCall('/api/v1/auth/login', { method: 'POST', body: { username: 'admin@tara.local', password: 'Admin123!' } })
  const adminToken = login.json.accessToken
  const envRes = await adminCall('/api/v1/environments', { method: 'POST', token: adminToken, body: { name: `sdk-lab-${Date.now()}`.slice(0, 60), isProduction: false } })
  const envId = envRes.json.id
  const domainCreate = await adminCall(`/api/v1/environments/${envId}/link-domains`, { method: 'POST', token: adminToken, body: { host: `sdk-${Date.now()}.example.test`, verificationMethod: 'DnsTxt' } })
  const domainId = domainCreate.json.id
  await adminCall(`/api/v1/environments/${envId}/link-domains/${domainId}/verify`, { method: 'POST', token: adminToken, body: { method: 'AdminApproval', evidence: 'sdk lab' } })
  await adminCall(`/api/v1/environments/${envId}/link-enterprise-policies`, { method: 'POST', token: adminToken, body: { name: 'sdk policy', apiRequestsPerMinute: 100 } })

  const consumerCreate = await adminCall(`/api/v1/environments/${envId}/link-api-consumers`, {
    method: 'POST', token: adminToken,
    body: { name: 'SDK Lab Consumer', scopes: ['links.view', 'links.create', 'links.update', 'links.disable', 'links.analytics.view'] },
  })
  if (consumerCreate.status !== 201) throw new Error(`consumer create failed ${consumerCreate.status} ${consumerCreate.text}`)
  const secret = consumerCreate.json.secret

  const client = new TaraLinkClient({
    baseUrl: base,
    apiKeyProvider: async () => secret,
    maxRetries: 0,
    timeoutMs: 15_000,
  })

  const empty = await client.getLinks(envId, 1, 20)
  check('TS SDK API-key auth GET links against real API', empty.total === 0 && Array.isArray(empty.items))

  const createReq = {
    title: 'TS SDK Link', domainId, slug: `sdk-${Date.now().toString(36)}`, destinationUrl: 'https://dest.example.test/sdk-ts',
  }
  const created = await client.createLink(envId, createReq, 'ts-create-1')
  const replay = await client.createLink(envId, createReq, 'ts-create-1')
  check('TS SDK create/idempotency/read', created.id === replay.id && created.shortUrl.includes('sdk-') && created.etag)

  const read = await client.getLinks(envId, 1, 10)
  check('TS SDK pagination response', read.total === 1 && read.items.length === 1)

  let etagConflict
  try {
    await client.updateLink(envId, created.id, { title: 'stale' }, '"stale-etag"')
  } catch (error) {
    if (error instanceof TaraLinkApiError) etagConflict = error
  }
  check('TS SDK ETag conflict maps ProblemDetails', etagConflict && etagConflict.status === 412)

  const updated = await client.updateLink(envId, created.id, { title: 'TS SDK Updated' }, created.etag)
  check('TS SDK update with If-Match', updated.title === 'TS SDK Updated' && updated.etag !== created.etag)

  const disabled = await client.disableLink(envId, created.id, updated.etag)
  check('TS SDK disable link with If-Match', disabled.isEnabled === false)

  let validationError
  try {
    await client.createLink(envId, { title: '', domainId, slug: 'bad slug', destinationUrl: 'not-a-url' }, 'ts-invalid')
  } catch (error) {
    if (error instanceof TaraLinkApiError) validationError = error
  }
  check('TS SDK validation error contract', validationError && validationError.status === 400 && Object.keys(validationError.errors).length > 0)

  const wrongClient = new TaraLinkClient({ baseUrl: base, apiKeyProvider: async () => 'tara_l4_deadbeefdeadbeef.wrong', maxRetries: 0 })
  let authError
  try { await wrongClient.getLinks(envId) } catch (error) { if (error instanceof TaraLinkApiError) authError = error }
  check('TS SDK authentication failure maps 401', authError && authError.status === 401)

  const aborted = new AbortController()
  aborted.abort()
  let abortThrown = false
  try { await client.getLinks(envId, 1, 1, aborted.signal) } catch { abortThrown = true }
  check('TS SDK AbortSignal cancellation', abortThrown)

  // Rate limit contract on a fresh environment/consumer with ApiRequestsPerMinute=1.
  const env2 = (await adminCall('/api/v1/environments', { method: 'POST', token: adminToken, body: { name: `sdk-rl-${Date.now()}`.slice(0, 60), isProduction: false } })).json.id
  await adminCall(`/api/v1/environments/${env2}/link-enterprise-policies`, { method: 'POST', token: adminToken, body: { name: 'sdk rate policy', apiRequestsPerMinute: 1 } })
  const consumer2 = await adminCall(`/api/v1/environments/${env2}/link-api-consumers`, { method: 'POST', token: adminToken, body: { name: 'SDK Rate Consumer', scopes: ['links.view'] } })
  const client2 = new TaraLinkClient({ baseUrl: base, apiKeyProvider: async () => consumer2.json.secret, maxRetries: 0 })
  await client2.getLinks(env2, 1, 1)
  let rateLimited
  try { await client2.getLinks(env2, 1, 1) } catch (error) { if (error instanceof TaraLinkApiError && error.status === 429) rateLimited = error }
  check('TS SDK 429 rate-limit contract mapping', rateLimited && rateLimited.status === 429 && rateLimited.code === 'consumer_rate_limit_exceeded',
    rateLimited ? `code=${rateLimited.code}` : 'no 429')

  console.log(JSON.stringify({ ok: true, checks }, null, 2))
} catch (error) {
  console.error(JSON.stringify({ ok: false, error: String(error?.stack ?? error), checks }, null, 2))
  process.exitCode = 1
} finally {
  if (child && child.exitCode === null) {
    if (process.platform === 'win32') { try { spawnSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore' }) } catch { } }
    try { child.kill() } catch { }
  }
}
