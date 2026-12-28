import path from 'node:path'
import { defineConfig } from '@playwright/test'

const artifacts = process.env.E2E_ARTIFACTS || path.resolve(process.cwd(), '../../artifacts/TARA-Link-E2E')

export default defineConfig({
  testDir: './e2e',
  timeout: 300_000,
  expect: { timeout: 15_000 },
  workers: 1,
  fullyParallel: false,
  retries: 0,
  reporter: [
    ['list'],
    ['json', { outputFile: path.join(artifacts, 'e2e-results.json') }],
    ['html', { outputFolder: path.join(artifacts, 'html-report'), open: 'never' }],
  ],
  outputDir: path.join(artifacts, 'test-artifacts'),
  use: {
    baseURL: process.env.PLAYWRIGHT_BASE_URL || 'http://127.0.0.1:5173',
    browserName: 'chromium',
    channel: process.env.PLAYWRIGHT_CHANNEL || 'chrome',
    headless: true,
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
    launchOptions: {
      args: [
        '--host-resolver-rules=MAP go.example.test 127.0.0.1, MAP l2.example.test 127.0.0.1, MAP l3.example.test 127.0.0.1, MAP dest.example.test 127.0.0.1',
        '--ignore-certificate-errors',
      ],
    },
  },
})
