import fs from 'node:fs'
import http from 'node:http'

const outPath = process.argv[2] || ''
const targetRps = Number(process.env.LOAD_TARGET_RPS || 100)
const warmupSeconds = Number(process.env.LOAD_WARMUP_SECONDS || 10)
const steadySeconds = Number(process.env.LOAD_STEADY_SECONDS || 30)
const cooldownSeconds = Number(process.env.LOAD_COOLDOWN_SECONDS || 5)
const timeoutMs = Number(process.env.LOAD_TIMEOUT_MS || 5000)
const maxInflight = Number(process.env.LOAD_MAX_INFLIGHT || Math.max(1000, targetRps * 5))
const scenario = process.env.LOAD_SCENARIO || 'link'
const targets = parseTargets()

const phases = [
  { name: 'warmup', seconds: warmupSeconds },
  { name: 'steady', seconds: steadySeconds },
  { name: 'cooldown', seconds: cooldownSeconds },
].filter(p => p.seconds > 0)
const phaseBounds = []
let cursorMs = 0
for (const phase of phases) {
  phaseBounds.push({ name: phase.name, startMs: cursorMs, endMs: cursorMs + phase.seconds * 1000 })
  cursorMs += phase.seconds * 1000
}
const totalMs = cursorMs
const steadyPhase = phaseBounds.find(p => p.name === 'steady')
if (!steadyPhase)
  throw new Error('Steady phase must be configured with LOAD_STEADY_SECONDS > 0.')
const intervalMs = 1000 / targetRps

function parseTargets() {
  if (process.env.LOAD_TARGETS_JSON) {
    const parsed = JSON.parse(process.env.LOAD_TARGETS_JSON)
    const list = Array.isArray(parsed) ? parsed : [parsed]
    if (list.length === 0 || list.some(x => !x || typeof x !== 'object'))
      throw new Error('LOAD_TARGETS_JSON must be a non-empty array.')
    return list
  }
  const rawUrl = process.env.LOAD_URL || 'http://127.0.0.1:5281/load'
  const parsed = new URL(rawUrl)
  return [{
    url: rawUrl,
    host: process.env.LOAD_HOST || parsed.host,
    expectStatus: Number(process.env.LOAD_EXPECT_STATUS || 302),
    expectLocation: process.env.LOAD_EXPECT_LOCATION || 'course=load',
    weight: 1,
  }]
}

function createCounters() {
  return {
    scheduled: 0,
    completed: 0,
    ok: 0,
    failed: 0,
    dropped: 0,
    statusCounts: {},
    errorCounts: {},
    latenciesMs: [],
  }
}

const agent = new http.Agent({ keepAlive: true, maxSockets: Math.max(64, maxInflight) })
const phaseCounters = Object.fromEntries(phaseBounds.map(p => [p.name, createCounters()]))
let inflight = 0
let iterationIndex = 0
let nextScheduledMs = 0
let completedAll = false

const publishResult = { configured: Boolean(process.env.LOAD_PUBLISH_URL), attempted: false }
const publishUrl = process.env.LOAD_PUBLISH_URL || ''
const publishToken = process.env.LOAD_PUBLISH_TOKEN || ''
const publishAtSeconds = Number(process.env.LOAD_PUBLISH_AT_SECONDS || 0)

function schedulePublish() {
  if (!publishUrl || publishAtSeconds <= 0 || publishAtSeconds * 1000 >= totalMs)
    return
  setTimeout(async () => {
    publishResult.attempted = true
    publishResult.atSeconds = publishAtSeconds
    const started = process.hrtime.bigint()
    publishResult.startedUtc = new Date().toISOString()
    try {
      const res = await fetch(publishUrl, {
        method: 'POST',
        headers: { authorization: `Bearer ${publishToken}`, 'content-type': 'application/json' },
        body: '{}',
      })
      const text = await res.text()
      publishResult.status = res.status
      publishResult.elapsedMs = Math.round((Number(process.hrtime.bigint() - started) / 1e6) * 100) / 100
      try { publishResult.response = JSON.parse(text) } catch { publishResult.responseText = text.slice(0, 500) }
    }
    catch (err) {
      publishResult.error = err.code || err.message
      publishResult.elapsedMs = Math.round((Number(process.hrtime.bigint() - started) / 1e6) * 100) / 100
    }
  }, publishAtSeconds * 1000)
}

function pickTarget() {
  let totalWeight = 0
  for (const t of targets) totalWeight += Math.max(1, Number(t.weight || 1))
  iterationIndex += 1
  let slot = iterationIndex % totalWeight
  for (const t of targets) {
    slot -= Math.max(1, Number(t.weight || 1))
    if (slot < 0) return t
  }
  return targets[0]
}

function phaseAt(elapsedMs) {
  for (const bound of phaseBounds) {
    if (elapsedMs < bound.endMs) return bound.name
  }
  return phaseBounds[phaseBounds.length - 1].name
}

function execute(target) {
  const phase = phaseAt(nextScheduledMs)
  const bucket = phaseCounters[phase]
  bucket.scheduled += 1
  if (inflight >= maxInflight) {
    bucket.dropped += 1
    bucket.errorCounts['max-inflight-dropped'] = (bucket.errorCounts['max-inflight-dropped'] || 0) + 1
    return
  }

  inflight += 1
  const started = process.hrtime.bigint()
  const parsed = new URL(target.url)
  let settled = false
  const finalize = (ok, reason, status, location) => {
    if (settled) return
    settled = true
    inflight -= 1
    const elapsedMs = Number(process.hrtime.bigint() - started) / 1e6
    bucket.completed += 1
    bucket.latenciesMs.push(elapsedMs)
    if (status !== undefined) {
      const key = String(status)
      bucket.statusCounts[key] = (bucket.statusCounts[key] || 0) + 1
    }
    if (ok) {
      bucket.ok += 1
    }
    else {
      bucket.failed += 1
      const key = reason || `unexpected:${status}:${location || ''}`
      bucket.errorCounts[key] = (bucket.errorCounts[key] || 0) + 1
    }
  }

  const req = http.request({
    hostname: parsed.hostname,
    port: parsed.port || 80,
    path: parsed.pathname + parsed.search,
    method: target.method || 'GET',
    agent,
    headers: { host: target.host, connection: 'keep-alive' },
  }, res => {
    const status = res.statusCode || 0
    const location = String(res.headers.location || '')
    const expectedStatus = Number(target.expectStatus ?? 200)
    const ok = status === expectedStatus && (!target.expectLocation || location.includes(target.expectLocation))
    res.resume()
    res.on('end', () => finalize(ok, `unexpected:status=${status};location=${location}`, status, location))
    res.on('error', err => finalize(false, `response:${err.code || err.message}`, status, location))
  })
  req.setTimeout(timeoutMs, () => req.destroy(new Error('timeout')))
  req.on('error', err => finalize(false, `request:${err.code || err.message}`))
  req.end()
}

const round = n => Math.round(n * 100) / 100
const percentile = (sorted, p) => sorted.length
  ? sorted[Math.min(sorted.length - 1, Math.max(0, Math.ceil((p / 100) * sorted.length) - 1))]
  : 0
const startedAt = new Date()
const startedPerf = performance.now()

function finish() {
  if (completedAll) return
  completedAll = true
  const completedAt = new Date()
  const steady = phaseCounters.steady
  const sorted = steady.latenciesMs.slice().sort((a, b) => a - b)
  const sum = sorted.reduce((a, b) => a + b, 0)
  const steadyMs = steadyPhase.endMs - steadyPhase.startMs
  const result = {
    scenario,
    startedUtc: startedAt.toISOString(),
    completedUtc: completedAt.toISOString(),
    targetRps,
    warmupSeconds,
    steadySeconds,
    cooldownSeconds,
    maxInflight,
    targets: targets.map(t => ({
      url: t.url,
      host: t.host,
      expectStatus: t.expectStatus,
      expectLocation: t.expectLocation,
      weight: Math.max(1, Number(t.weight || 1)),
    })),
    steady: {
      scheduledIterations: steady.scheduled,
      completedIterations: steady.completed,
      achievedRps: round(steady.completed / (steadyMs / 1000)),
      droppedIterations: steady.dropped,
      successfulRequests: steady.ok,
      failedRequests: steady.failed,
      errorRatePercent: round(steady.completed + steady.dropped ? (steady.failed + steady.dropped) / (steady.completed + steady.dropped) * 100 : 100),
      statusCounts: steady.statusCounts,
      errorCounts: steady.errorCounts,
      latencyMs: {
        min: round(sorted[0] || 0),
        avg: round(steady.completed ? sum / steady.completed : 0),
        p50: round(percentile(sorted, 50)),
        p95: round(percentile(sorted, 95)),
        p99: round(percentile(sorted, 99)),
        max: round(sorted[sorted.length - 1] || 0),
      },
    },
    phases: Object.fromEntries(phaseBounds.map(p => {
      const c = phaseCounters[p.name]
      const s = c.latenciesMs.slice().sort((a, b) => a - b)
      return [p.name, {
        seconds: (p.endMs - p.startMs) / 1000,
        scheduled: c.scheduled,
        completed: c.completed,
        dropped: c.dropped,
        ok: c.ok,
        failed: c.failed,
        statusCounts: c.statusCounts,
        errorCounts: c.errorCounts,
        p50: round(percentile(s, 50)),
        p95: round(percentile(s, 95)),
        p99: round(percentile(s, 99)),
        max: round(s[s.length - 1] || 0),
      }]
    })),
    publishDuringLoad: publishResult.configured ? publishResult : null,
  }
  if (outPath)
    fs.writeFileSync(outPath, `${JSON.stringify(result, null, 2)}\n`, 'utf8')
  console.log(JSON.stringify(result, null, 2))
  agent.destroy()
  const steadyDroppedPercent = steady.scheduled + steady.dropped > 0
    ? (steady.dropped / (steady.scheduled + steady.dropped)) * 100
    : 100
  const maxErrorRate = Number(process.env.LOAD_MAX_ERROR_RATE_PERCENT || 1)
  const maxDroppedPercent = Number(process.env.LOAD_MAX_DROPPED_PERCENT || 1)
  if (steady.completed === 0 || result.steady.errorRatePercent > maxErrorRate || steadyDroppedPercent > maxDroppedPercent)
    process.exitCode = 1
}

function tick() {
  const elapsed = performance.now() - startedPerf
  while (nextScheduledMs <= elapsed && nextScheduledMs < totalMs) {
    execute(pickTarget())
    nextScheduledMs += intervalMs
  }
  if (elapsed >= totalMs) {
    if (inflight === 0)
      finish()
    else
      setTimeout(tick, 25)
    return
  }
  const delay = Math.max(1, Math.min(25, nextScheduledMs - (performance.now() - startedPerf)))
  setTimeout(tick, delay)
}

schedulePublish()
tick()
