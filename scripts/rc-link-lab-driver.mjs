import { spawn, spawnSync } from 'node:child_process'
import fs from 'node:fs'
import http from 'node:http'
import path from 'node:path'

function arg(name, fallback = '') {
  const idx = process.argv.indexOf(`--${name}`)
  return idx >= 0 && idx + 1 < process.argv.length ? process.argv[idx + 1] : fallback
}

const root = path.resolve(arg('root'))
const workDir = path.resolve(arg('work-dir'))
const dbName = arg('db-name')
const managementDll = path.resolve(arg('management-dll'))
const sandboxRoot = path.resolve(arg('sandbox-root'))
const connectionString = `Server=(localdb)\\mssqllocaldb;Database=${dbName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30`
const api1Port = Number(arg('api1-port', '5291'))
const api2Port = Number(arg('api2-port', '5292'))
const api1 = `http://127.0.0.1:${api1Port}`
const api2 = `http://127.0.0.1:${api2Port}`

fs.mkdirSync(workDir, { recursive: true })
const children = []
const received = []
const checks = []
let server

function check(name, condition, detail) {
  checks.push({ name, passed: Boolean(condition), detail })
  if (!condition) console.error(`[FAIL] ${name}: ${detail ?? ''}`)
  else console.log(`[PASS] ${name}`)
  if (!condition) throw new Error(`Lab check failed: ${name} ${detail ?? ''}`)
}

function apiEnv() {
  return {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    TARA_SANDBOX_ROOT: sandboxRoot,
    ConnectionStrings__TARA_DB: connectionString,
    Tara__UseInMemoryDatabase: 'false',
    Tara__Pilot__SeedDefaults: 'false',
    Tara__Integrations__RabbitMq__Enabled: 'false',
    Tara__Integrations__Rasa__Enabled: 'false',
    Tara__Link__Enabled: 'true',
    Tara__Link__PublicScheme: 'https',
    Tara__Link__ApiRateLimit__Enabled: 'false',
    Tara__Link__Analytics__Enabled: 'false',
    Tara__Link__Qr__Enabled: 'true',
    Tara__Link__Password__Enabled: 'true',
    Tara__Link__Usage__Enabled: 'true',
    Tara__Link__AccessPolicy__Enabled: 'true',
    Tara__Link__BotDetection__Enabled: 'true',
    Tara__Link__Bulk__Enabled: 'true',
    Tara__Link__Retention__Enabled: 'true',
    Tara__Link__Jobs__WorkerEnabled: 'false',
    Tara__Link__Routing__Enabled: 'true',
    Tara__Link__Routing__ExperimentsEnabled: 'true',
    Tara__Link__Health__Enabled: 'true',
    Tara__Link__Health__ProbeWorkerEnabled: 'false',
    Tara__Link__Analytics__RollupsEnabled: 'false',
    Tara__Link__Enterprise__Enabled: 'true',
    Tara__Link__Enterprise__PoliciesEnabled: 'true',
    Tara__Link__Enterprise__ApplicationsEnabled: 'true',
    Tara__Link__Enterprise__ApiConsumersEnabled: 'true',
    Tara__Link__Enterprise__WebhooksEnabled: 'true',
    Tara__Link__Enterprise__CampaignsEnabled: 'true',
    Tara__Link__Enterprise__ConversionsEnabled: 'true',
    Tara__Link__Enterprise__NotificationsEnabled: 'true',
    Tara__Link__Enterprise__ScheduledReportsEnabled: 'true',
    Tara__Link__Enterprise__DashboardEnabled: 'true',
    Tara__Link__Enterprise__AutomationEnabled: 'false',
    Tara__Link__Webhooks__SecretEncryptionKey: 'rc-lab-only-webhook-secret-key-32chars!!',
    Tara__Link__Webhooks__AllowPrivateNetworks: 'true',
    Tara__Link__Webhooks__WorkerIntervalSeconds: '1',
    Tara__Link__Webhooks__WorkerLeaseSeconds: '10',
    Tara__Link__Webhooks__WorkerBatchSize: '20',
    Tara__Link__Notifications__WorkerIntervalSeconds: '1',
    Tara__Link__Notifications__WorkerLeaseSeconds: '10',
    Tara__Link__Notifications__WorkerBatchSize: '20',
    Tara__Link__ScheduledReports__WorkerIntervalSeconds: '5',
    Tara__Integrations__Outbox__WorkerLeaseSeconds: '10',
    Tara__Jwt__Issuer: 'TARA',
    Tara__Jwt__Audience: 'TARA.Console',
    Tara__Jwt__SigningKey: 'dev-only-signing-key-change-in-production-min-32-chars!!',
    Tara__DevAuth__Users__0__Username: 'admin@tara.local',
    Tara__DevAuth__Users__0__Password: 'Admin123!',
    Tara__DevAuth__Users__0__Role: 'Admin',
    Tara__DevAuth__Users__0__DisplayName: 'TARA Admin',
  }
}

function startApi(port, label) {
  const log = fs.openSync(path.join(workDir, `${label}.log`), 'a')
  const child = spawn('dotnet', [managementDll, '--urls', `http://127.0.0.1:${port}`], {
    cwd: root, env: apiEnv(), stdio: ['ignore', log, log], windowsHide: true,
  })
  child.on('exit', () => { /* observed by waitLive/exit alarms */ })
  children.push(child)
  return child
}

async function waitLive(base, timeoutMs = 90_000) {
  const deadline = Date.now() + timeoutMs
  while (Date.now() < deadline) {
    try {
      const res = await fetch(`${base}/health/live`)
      if (res.ok) return
    } catch { /* retry */ }
    await new Promise(r => setTimeout(r, 500))
  }
  throw new Error(`API did not become live: ${base}`)
}

async function call(base, pathname, { method = 'GET', token, body, headers = {} } = {}) {
  const res = await fetch(`${base}${pathname}`, {
    method,
    headers: {
      ...(token ? { authorization: `Bearer ${token}` } : {}),
      ...(body !== undefined ? { 'content-type': 'application/json' } : {}),
      ...headers,
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })
  const text = await res.text()
  let json
  try { json = JSON.parse(text) } catch { json = undefined }
  return { status: res.status, json, text }
}

async function login(base) {
  const res = await call(base, '/api/v1/auth/login', { method: 'POST', body: { username: 'admin@tara.local', password: 'Admin123!' } })
  if (res.status !== 200) throw new Error(`login failed ${res.status} ${res.text}`)
  return res.json.accessToken
}

async function createEnv(base, token, prefix) {
  const res = await call(base, '/api/v1/environments', { method: 'POST', token, body: { name: `${prefix}-${Date.now()}-${Math.floor(Math.random() * 1e6)}`.slice(0, 60), isProduction: false } })
  if (res.status !== 200 && res.status !== 201) throw new Error(`env create failed ${res.status} ${res.text}`)
  return res.json.id
}

async function createVerifiedDomain(base, token, envId, host) {
  const create = await call(base, `/api/v1/environments/${envId}/link-domains`, { method: 'POST', token, body: { host, verificationMethod: 'DnsTxt' } })
  if (create.status !== 201 && create.status !== 200) throw new Error(`domain create failed ${create.status} ${create.text}`)
  const id = create.json.id
  const verify = await call(base, `/api/v1/environments/${envId}/link-domains/${id}/verify`, { method: 'POST', token, body: { method: 'AdminApproval', evidence: 'rc lab' } })
  if (!verify.status.toString().startsWith('2')) throw new Error(`domain verify failed ${verify.status} ${verify.text}`)
  return id
}

async function createPolicy(base, token, envId, policy) {
  const res = await call(base, `/api/v1/environments/${envId}/link-enterprise-policies`, { method: 'POST', token, body: { name: 'RC lab policy', ...policy } })
  if (res.status !== 201) throw new Error(`policy create failed ${res.status} ${res.text}`)
  return res.json
}

async function waitUntil(fn, timeoutMs, label) {
  const deadline = Date.now() + timeoutMs
  let last
  while (Date.now() < deadline) {
    last = await fn()
    if (last) return true
    await new Promise(r => setTimeout(r, 500))
  }
  throw new Error(`Timeout waiting for ${label}: last=${JSON.stringify(last)}`)
}

function sleep(ms) { return new Promise(r => setTimeout(r, ms)) }

async function stopChild(child) {
  if (!child || child.exitCode !== null) return
  if (process.platform === 'win32') {
    try { spawnSync('taskkill', ['/PID', String(child.pid), '/T', '/F'], { stdio: 'ignore' }) } catch { /* fallback below */ }
  }
  if (child.exitCode === null) { try { child.kill() } catch { } }
  const deadline = Date.now() + 10_000
  while (child.exitCode === null && Date.now() < deadline) await sleep(100)
  if (child.exitCode === null) { try { child.kill('SIGKILL') } catch { } }
}

async function waitExit(child, timeoutMs = 10_000) {
  const deadline = Date.now() + timeoutMs
  while (child.exitCode === null && Date.now() < deadline) await sleep(100)
  return child.exitCode !== null
}

async function main() {
  server = http.createServer((req, res) => {
    let body = ''
    req.on('data', c => { body += c })
    req.on('end', () => {
      received.push({ path: req.url, headers: req.headers, body })
      res.writeHead(200, { 'content-type': 'application/json' })
      res.end('{"ok":true}')
    })
  })
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  const receiverPort = server.address().port

  let api1Child = startApi(api1Port, 'api1')
  await waitLive(api1)
  const api2Child = startApi(api2Port, 'api2')
  await waitLive(api2)
  const token = await login(api1)

  // ---- Distributed hard quota: links, webhooks, domains ----
  const envA = await createEnv(api1, token, 'rc-quota')
  const domainA = await createVerifiedDomain(api1, token, envA, `rcq-${Date.now()}.example.test`)
  await createPolicy(api1, token, envA, { maxActiveLinks: 1, maxWebhooks: 1 })
  const linkStatuses = await Promise.all(Array.from({ length: 10 }, async (_, i) => {
    const base = i % 2 === 0 ? api1 : api2
    const res = await call(base, `/api/v1/environments/${envA}/links`, {
      method: 'POST', token,
      body: { title: `RC quota ${i}`, domainId: domainA, slug: `rcq-${Date.now().toString(36)}-${i}`, destinationUrl: `https://dest.example.test/q/${i}` },
    })
    return res.status
  }))
  const linkList = await call(api1, `/api/v1/environments/${envA}/links?status=all&page=1&pageSize=100`, { token })
  check('concurrent hard link quota across 2 processes', linkStatuses.filter(s => s === 201).length === 1 && linkStatuses.filter(s => s === 409 || s === 429).length === 9 && linkList.json.total === 1,
    `statuses=${JSON.stringify(linkStatuses)} total=${linkList.json?.total}`)

  const webhookStatuses = await Promise.all(Array.from({ length: 6 }, async (_, i) => {
    const base = i % 2 === 0 ? api1 : api2
    const res = await call(base, `/api/v1/environments/${envA}/link-webhooks`, {
      method: 'POST', token,
      body: { name: `RC quota hook ${i}`, url: `https://hooks-${Date.now()}-${i}.example.test/hook`, eventTypes: ['tara.link.created'] },
    })
    return res.status
  }))
  const hooks = await call(api1, `/api/v1/environments/${envA}/link-webhooks`, { token })
  check('concurrent max webhooks quota across 2 processes', webhookStatuses.filter(s => s === 201).length === 1 && webhookStatuses.filter(s => s === 409 || s === 429).length === 5 && Array.isArray(hooks.json) && hooks.json.length === 1,
    `statuses=${JSON.stringify(webhookStatuses)} hooks=${Array.isArray(hooks.json) ? hooks.json.length : hooks.json}`)

  const envB = await createEnv(api1, token, 'rc-domain')
  await createPolicy(api1, token, envB, { maxCustomDomains: 1 })
  const domainStatuses = await Promise.all(Array.from({ length: 6 }, async (_, i) => {
    const base = i % 2 === 0 ? api1 : api2
    const res = await call(base, `/api/v1/environments/${envB}/link-domains`, { method: 'POST', token, body: { host: `rcd-${Date.now()}-${i}.example.test`, verificationMethod: 'DnsTxt' } })
    return res.status
  }))
  const domains = await call(api1, `/api/v1/environments/${envB}/link-domains`, { token })
  check('concurrent hard custom-domain quota across 2 processes', domainStatuses.filter(s => s === 201).length === 1 && domainStatuses.filter(s => s === 409 || s === 429).length === 5 && Array.isArray(domains.json) && domains.json.length === 1,
    `statuses=${JSON.stringify(domainStatuses)} domains=${Array.isArray(domains.json) ? domains.json.length : domains.json}`)

  const envC = await createEnv(api1, token, 'rc-consumer')
  await createPolicy(api1, token, envC, { apiRequestsPerMinute: 1 })
  const consumerCreate = await call(api1, `/api/v1/environments/${envC}/link-api-consumers`, { method: 'POST', token, body: { name: 'RC lab consumer', scopes: ['links.view'] } })
  if (consumerCreate.status !== 201) throw new Error(`consumer create failed ${consumerCreate.status} ${consumerCreate.text}`)
  const consumerSecret = consumerCreate.json.secret
  const consumerStatuses = await Promise.all([api1, api2].map(async base => {
    const res = await call(base, `/api/v1/environments/${envC}/links?page=1&pageSize=1`, { headers: { 'X-Tara-Api-Key': consumerSecret } })
    return res.status
  }))
  check('concurrent API consumer per-minute quota across 2 processes', consumerStatuses.filter(s => s === 200).length === 1 && consumerStatuses.filter(s => s === 429).length === 1,
    `statuses=${JSON.stringify(consumerStatuses)}`)

  // ---- Distributed workers: outbox fan-out, webhook delivery, notifications, duplicate suppression ----
  const envD = await createEnv(api1, token, 'rc-workers')
  const domainD = await createVerifiedDomain(api1, token, envD, `rcw-${Date.now()}.example.test`)
  const subRes = await call(api1, `/api/v1/environments/${envD}/link-webhooks`, {
    method: 'POST', token,
    body: {
      name: 'RC lab receiver', url: `http://127.0.0.1:${receiverPort}/hook`, eventTypes: ['tara.link.created'],
      allowPrivateNetwork: true, allowedPrivateHosts: ['127.0.0.1'], maxAttempts: 3, timeoutSeconds: 5,
    },
  })
  if (subRes.status !== 201) throw new Error(`lab webhook create failed ${subRes.status} ${subRes.text}`)
  const ruleRes = await call(api1, `/api/v1/environments/${envD}/link-notification-rules`, {
    method: 'POST', token,
    body: {
      name: 'RC lab rule', eventType: 'tara.link.created', channel: 'Email', severity: 'High',
      recipientRefs: ['lab-ops'], templateRef: 'default', enabled: true, dedupWindowSeconds: 0, cooldownSeconds: 0,
    },
  })
  if (ruleRes.status !== 201) throw new Error(`lab rule create failed ${ruleRes.status} ${ruleRes.text}`)

  const createLabLink = async (base, i) => {
    const res = await call(base, `/api/v1/environments/${envD}/links`, {
      method: 'POST', token,
      body: { title: `RC worker link ${i}`, domainId: domainD, slug: `rcw-${Date.now().toString(36)}-${i}-${Math.floor(Math.random() * 1000)}`, destinationUrl: `https://dest.example.test/w/${i}` },
    })
    if (res.status !== 201) throw new Error(`lab link create failed ${res.status} ${res.text}`)
    return res.json.id
  }

  const linkIds = []
  for (let i = 0; i < 5; i++) linkIds.push(await createLabLink(i % 2 === 0 ? api1 : api2, i))

  const workerSnapshot = async (base = api1) => {
    const deliveries = await call(base, `/api/v1/environments/${envD}/link-webhooks/deliveries?page=1&pageSize=100`, { token })
    const notifications = await call(base, `/api/v1/environments/${envD}/link-notifications?page=1&pageSize=100`, { token })
    const createdEvents = received.filter(r => String(r.headers['x-tara-event-type'] ?? '') === 'tara.link.created')
    return {
      deliveries: Array.isArray(deliveries.json) ? deliveries.json : [],
      notifications: Array.isArray(notifications.json) ? notifications.json : [],
      createdEvents,
    }
  }

  await waitUntil(async () => {
    const s = await workerSnapshot()
    return s.deliveries.filter(d => d.status === 'Succeeded').length >= 5 &&
      s.notifications.filter(n => n.status === 'Simulated' && n.provider === 'rasa-testdouble').length >= 5 &&
      s.createdEvents.length >= 5
  }, 45_000, 'multi-process outbox/webhook/notification processing')

  const snap1 = await workerSnapshot()
  const deliveryEventIds = snap1.deliveries.map(d => d.eventId)
  const notificationEventIds = snap1.notifications.map(n => n.eventId)
  check('multi-process outbox->webhook delivery processed once per event',
    snap1.deliveries.filter(d => d.status === 'Succeeded').length === 5 && new Set(deliveryEventIds).size === 5 && snap1.createdEvents.length === 5 && new Set(snap1.createdEvents.map(e => e.headers['x-tara-event-id'])).size === 5,
    `deliveries=${snap1.deliveries.length} success=${snap1.deliveries.filter(d => d.status === 'Succeeded').length} received=${snap1.createdEvents.length} uniqueEvents=${new Set(deliveryEventIds).size}`)
  check('multi-process notifications simulated/test-double only and once per event',
    snap1.notifications.length === 5 && snap1.notifications.every(n => n.status === 'Simulated' && n.provider === 'rasa-testdouble') && new Set(notificationEventIds).size === 5,
    `notifications=${snap1.notifications.length} statuses=${JSON.stringify(snap1.notifications.map(n => n.status))}`)

  // ---- Worker process down/restart: remaining Management API continues processing ----
  await stopChild(api1Child)
  const api1Stopped = await waitExit(api1Child, 5_000)
  check('management API process stopped (down scenario)', api1Stopped, `exitCode=${api1Child.exitCode}`)
  for (let i = 5; i < 8; i++) linkIds.push(await createLabLink(api2, i))
  await waitUntil(async () => {
    const s = await workerSnapshot(api2)
    return s.deliveries.filter(d => d.status === 'Succeeded').length >= 8 &&
      s.notifications.filter(n => n.status === 'Simulated').length >= 8 &&
      s.createdEvents.length >= 8
  }, 45_000, 'single remaining API processes events')
  const snap2 = await workerSnapshot(api2)
  check('single remaining process processed new events without duplicates',
    snap2.deliveries.filter(d => d.status === 'Succeeded').length === 8 && snap2.createdEvents.length === 8 && new Set(snap2.createdEvents.map(e => e.headers['x-tara-event-id'])).size === 8,
    `deliveries=${snap2.deliveries.length} received=${snap2.createdEvents.length}`)

  api1Child = startApi(api1Port, 'api1-restarted')
  await waitLive(api1)
  await createLabLink(api1, 8)
  await waitUntil(async () => {
    const s = await workerSnapshot()
    return s.deliveries.filter(d => d.status === 'Succeeded').length >= 9 &&
      s.notifications.filter(n => n.status === 'Simulated').length >= 9 &&
      s.createdEvents.length >= 9
  }, 45_000, 'restarted API participates in processing')
  const snap3 = await workerSnapshot()
  check('restarted worker process processed event exactly once',
    snap3.deliveries.filter(d => d.status === 'Succeeded').length === 9 && snap3.createdEvents.length === 9 && new Set(snap3.createdEvents.map(e => e.headers['x-tara-event-id'])).size === 9,
    `deliveries=${snap3.deliveries.length} received=${snap3.createdEvents.length}`)

  console.log(JSON.stringify({ ok: true, checks, receiverPort, api1Port, api2Port, dbName }, null, 2))
}

try {
  await main()
} catch (error) {
  console.error(JSON.stringify({ ok: false, error: String(error?.stack ?? error), checks }, null, 2))
  process.exitCode = 1
} finally {
  for (const child of children) { try { await stopChild(child) } catch { } }
  if (server) await new Promise(resolve => server.close(resolve))
}
