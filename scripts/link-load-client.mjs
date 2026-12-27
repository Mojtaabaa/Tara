import fs from 'node:fs'
import http from 'node:http'

const outPath = process.argv[2] || ''
const target = new URL(process.env.LOAD_URL || 'http://127.0.0.1:5281/load')
const hostHeader = process.env.LOAD_HOST || 'go.load.test'
const concurrency = Number(process.env.LOAD_CONCURRENCY || 50)
const durationSeconds = Number(process.env.LOAD_DURATION_SECONDS || 15)
const warmupSeconds = Number(process.env.LOAD_WARMUP_SECONDS || 2)
const timeoutMs = Number(process.env.LOAD_TIMEOUT_MS || 5000)
const expectedStatus = Number(process.env.LOAD_EXPECT_STATUS || 302)
const expectedLocation = process.env.LOAD_EXPECT_LOCATION || 'course=load'
const scenario = process.env.LOAD_SCENARIO || 'link-redirect'

const agent = new http.Agent({ keepAlive: true, maxSockets: concurrency })

function createCounter() {
  return {
    total: 0,
    ok: 0,
    failed: 0,
    statusCounts: {},
    errorCounts: {},
    latenciesMs: [],
  }
}

let counter = createCounter()
let measuring = false

function recordFailure(reason) {
  counter.failed += 1
  counter.errorCounts[reason] = (counter.errorCounts[reason] || 0) + 1
}

function hit() {
  return new Promise(resolve => {
    const started = process.hrtime.bigint()
    let settled = false
    const finish = (ok, reason, status, location) => {
      if (settled) return
      settled = true
      if (measuring) {
        counter.total += 1
        if (status !== undefined) {
          const key = String(status)
          counter.statusCounts[key] = (counter.statusCounts[key] || 0) + 1
        }
        const elapsedMs = Number(process.hrtime.bigint() - started) / 1e6
        counter.latenciesMs.push(elapsedMs)
        if (ok) {
          counter.ok += 1
        }
        else {
          recordFailure(reason || `invalid-response:status=${status};location=${location || ''}`)
        }
      }
      resolve()
    }

    const req = http.request({
      hostname: target.hostname,
      port: target.port,
      path: target.pathname + target.search,
      method: 'GET',
      agent,
      headers: { host: hostHeader, connection: 'keep-alive' },
    }, res => {
      const status = res.statusCode || 0
      const location = String(res.headers.location || '')
      const ok = status === expectedStatus && (expectedStatus < 300 || expectedStatus >= 400 || location.includes(expectedLocation))
      res.resume()
      res.on('end', () => finish(ok, `unexpected-response:status=${status};location=${location}`, status, location))
      res.on('error', err => finish(false, `response-error:${err.code || err.message}`, status, location))
    })

    req.setTimeout(timeoutMs, () => {
      req.destroy(new Error('timeout'))
    })
    req.on('error', err => finish(false, `request-error:${err.code || err.message}`))
    req.end()
  })
}

async function runFor(seconds) {
  const end = Date.now() + seconds * 1000
  const workers = Array.from({ length: concurrency }, async () => {
    while (Date.now() < end)
      await hit()
  })
  await Promise.all(workers)
}

function percentile(sorted, p) {
  if (sorted.length === 0) return 0
  const index = Math.min(sorted.length - 1, Math.max(0, Math.ceil((p / 100) * sorted.length) - 1))
  return sorted[index]
}

if (warmupSeconds > 0)
  await runFor(warmupSeconds)

measuring = true
counter = createCounter()
const startedUtc = new Date().toISOString()
const started = process.hrtime.bigint()
await runFor(durationSeconds)
const wallMs = Number(process.hrtime.bigint() - started) / 1e6
measuring = false
agent.destroy()

const sorted = counter.latenciesMs.slice().sort((a, b) => a - b)
const sum = sorted.reduce((a, b) => a + b, 0)
const rounded = n => Math.round(n * 100) / 100
const result = {
  scenario,
  startedUtc,
  completedUtc: new Date().toISOString(),
  url: target.toString(),
  hostHeader,
  concurrency,
  durationSeconds,
  warmupSeconds,
  wallMs: rounded(wallMs),
  totalRequests: counter.total,
  successfulRequests: counter.ok,
  failedRequests: counter.failed,
  throughputRps: rounded(counter.total / (wallMs / 1000)),
  statusCounts: counter.statusCounts,
  errorCounts: counter.errorCounts,
  latencyMs: {
    min: rounded(sorted[0] || 0),
    avg: rounded(counter.total ? sum / counter.total : 0),
    p50: rounded(percentile(sorted, 50)),
    p95: rounded(percentile(sorted, 95)),
    p99: rounded(percentile(sorted, 99)),
    max: rounded(sorted[sorted.length - 1] || 0),
  },
}

if (outPath)
  fs.writeFileSync(outPath, `${JSON.stringify(result, null, 2)}\n`, 'utf8')

console.log(JSON.stringify(result, null, 2))
if (result.totalRequests === 0 || result.failedRequests !== 0)
  process.exitCode = 1
