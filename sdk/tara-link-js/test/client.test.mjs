import test from 'node:test'
import assert from 'node:assert/strict'
import { TaraLinkApiError, TaraLinkClient } from '../dist/index.js'

test('sends api key header and parses json', async () => {
  let seen
  const client = new TaraLinkClient({
    baseUrl: 'https://tara.example/',
    apiKeyProvider: () => 'tara_l4_test.secret',
    fetchImpl: async (url, init) => {
      seen = { url, init }
      return new Response(JSON.stringify({ items: [], page: 1, pageSize: 20, total: 0 }), { status: 200, headers: { 'content-type': 'application/json' } })
    },
  })
  const result = await client.getLinks('env-1')
  assert.equal(result.total, 0)
  assert.equal(seen.init.headers['x-tara-api-key'], 'tara_l4_test.secret')
  assert.equal(seen.url, 'https://tara.example/api/v1/environments/env-1/links?page=1&pageSize=20')
})

test('maps ProblemDetails and never retries unsafe writes without idempotency key', async () => {
  let calls = 0
  const client = new TaraLinkClient({
    baseUrl: 'https://tara.example',
    maxRetries: 2,
    tokenProvider: () => 'jwt-token',
    fetchImpl: async () => {
      calls++
      return new Response(JSON.stringify({ title: 'Quota exceeded', detail: 'Active link limit reached', code: 'quota_exceeded', traceId: 'abc', errors: { q: ['limit'] } }), { status: 409 })
    },
  })
  await assert.rejects(
    () => client.createLink('env-1', { title: 'x' }),
    error => error instanceof TaraLinkApiError && error.status === 409 && error.code === 'quota_exceeded' && error.traceId === 'abc' && error.errors.q[0] === 'limit',
  )
  assert.equal(calls, 1)
})

test('abort signal is forwarded', async () => {
  const client = new TaraLinkClient({
    baseUrl: 'https://tara.example',
    fetchImpl: async (_url, init) => {
      assert.ok(init.signal instanceof AbortSignal)
      return new Response('{}', { status: 200, headers: { 'content-type': 'application/json' } })
    },
  })
  const controller = new AbortController()
  await client.getDeveloperInfo('env-1', controller.signal)
})

test('pre-aborted signal rejects before fetch and aborts without retry', async () => {
  let called = 0
  const client = new TaraLinkClient({
    baseUrl: 'https://tara.example',
    maxRetries: 2,
    fetchImpl: async () => { called++; return new Response('{}', { status: 200 }) },
  })
  const controller = new AbortController()
  controller.abort()
  await assert.rejects(() => client.getLinks('env-1', 1, 20, controller.signal), /abort/i)
  assert.equal(called, 0)
})
