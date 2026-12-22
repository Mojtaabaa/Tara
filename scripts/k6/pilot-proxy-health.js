import http from 'k6/http'
import { check } from 'k6'

const baseUrl = __ENV.TARA_PROXY_BASE || 'http://127.0.0.1:5081'

export const options = {
  vus: Number(__ENV.K6_VUS || 5),
  duration: __ENV.K6_DURATION || '30s',
  thresholds: {
    http_req_failed: [`rate<${__ENV.K6_MAX_FAIL_RATE || 0.02}`],
    http_req_duration: [`p(95)<${__ENV.K6_P95_MS || 500}`],
  },
}

export default function () {
  const res = http.get(`${baseUrl}/health/live`)
  check(res, {
    'live 200': r => r.status === 200,
  })
}