# DNS & TLS Validation Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Overall status: **PARTIAL / real production DNS+TLS validation PENDING**  
> Automated DNS parser/service tests: **PASS** (`DnsTxtResolverTests` 9/9, Link API DNS verification tests PASS in full suite)  
> Production DNS/TLS endpoint available in this environment: **No** (no production domain, authoritative DNS control, IIS/VIP TLS binding)

## 1. Completed Validation (Executed)

### 1.1 Custom DNS TXT Resolver Hardening

`src/ControlPlane/TARA.Persistence/Links/DnsTxtResolver.cs` was hardened while keeping the approved dependency set (no new package). Implemented behavior:

- UDP query with per-query timeout (`CancellationTokenSource`), response ID match, QR/question validation.
- TCP fallback on UDP `TC` (truncated) responses.
- Status normalization: `Ok`, `NoData`, `NotFound`, `Timeout`, `TemporaryFailure`, `Truncated`, `Error`; RCODE mapping (`NXDOMAIN` -> `NotFound`, `NOERROR` empty -> `NoData`, `SERVFAIL` -> `TemporaryFailure`).
- Multiple TXT RR handling + split character-string concatenation per RR, minimum TTL across records.
- IDN/Punycode label encoding with underscore allowed; rejects empty/control/overlong labels and malformed response payloads.
- Configurable `ResolverAddress`; uses `IDnsTxtResolver` abstraction for tests.

Tests (`tests/TARA.UnitTests/Links/DnsTxtResolverTests.cs`, 9 tests, all PASS):

1. `ParseResponse_reads_TXT_record_with_split_character_strings`
2. `ParseResponse_reads_multiple_TXT_records_and_minimum_ttl`
3. `ParseResponse_maps_NXDOMAIN_to_NotFound`
4. `ParseResponse_maps_empty_NOERROR_to_NoData`
5. `ParseResponse_maps_SERVFAIL_to_TemporaryFailure`
6. `ParseResponse_marks_truncated_flag`
7. `ParseResponse_rejects_mismatched_id_and_malformed_payloads`
8. `BuildTxtQuery_encodes_question_for_punycode_name`
9. `NormalizeQueryName_rejects_empty_controls_and_long_labels`

### 1.2 Domain Verification State Machine

`LinkDomainService` now records normalized `DnsStatus` on failures and does not auto-verify; expired challenges are marked expired and rotated; already-verified re-check does not reissue the original token; mismatched TXT keeps previous pending token; pending verification map filters expired records.

Integration tests in `LinkApiIntegrationTests` (PASS):

- `Dns_txt_verification_marks_domain_verified_only_when_token_matches`
- `Dns_verification_failures_do_not_verify_and_verified_token_is_not_reissued`

Full suite at final run: `160 passed / 0 failed`.

### 1.3 Validation Script Smoke Check

`scripts/Validate-TaraLinkDnsTls.ps1` parses and runs with `-SkipDns -SkipTls` (smoke only; no real DNS/TLS host was validated).

## 2. Pending: Real Authoritative DNS & TLS Validation

Why pending: this workspace/lab has no authoritative DNS zone for a production short domain, no publicly resolvable challenge record, and no IIS/VIP TLS binding with a real certificate. Unit tests use a fake `IDnsTxtResolver`; they do not validate real DNS propagation, DNSSEC/EDNS behavior, or the production certificate chain.

### Runbook / Commands (execute in staging or production-approved window)

1. In TARA Console/Management API create the short domain (e.g. `go.example.ir`) and obtain `verificationRecordName` (`_tara-link.go.example.ir`) and `verificationToken` from domain DTO.
2. Publish TXT at authoritative DNS:
   ```text
   _tara-link.go.example.ir. 300 IN TXT "<verificationToken>"
   ```
3. Wait for propagation (TTL 300 or zone policy), then verify with:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Validate-TaraLinkDnsTls.ps1 `
     -Domain go.example.ir `
     -ExpectedToken "<verificationToken>" `
     -TlsHost go.example.ir `
     -TlsPort 443 `
     -HttpPath /health/ready `
     -ExpectedHttpStatus 200 `
     -OutputJson .\artifacts\dns-tls-go-example-ir.json
   ```
   Optional: `-DnsServer 1.1.1.1` to test an explicit resolver; verify public resolver and in-network resolver separately.
4. In TARA call domain verify (`DnsTxt`); confirm `verificationStatus=Verified`, `dnsStatus=Ok`, `lastDnsCheckedUtc`, audit/outbox domain verified event.
5. Bind TLS certificate in IIS/VIP/Windows Certificate Store for the short host; ensure the leaf certificate covers the host, chain is trusted, and expiry is ≥ 14 days. Record thumbprint/expiry in domain metadata as per runbook.
6. Confirm `GET`/`HEAD` redirect behavior over HTTPS with production Host and `Cache-Control: no-store`; confirm unknown host/404 error page behavior.
7. Repeat failure-path checks: remove/change TXT and re-verify -> stays verified at L1 but records re-check `DnsStatus`/evidence without rotating token; NXDOMAIN/SERVFAIL/timeout produce non-Ok `DnsStatus` and do not verify.
8. Save `artifacts/dns-tls-*.json`, DNS query outputs, certificate details and test evidence in the release approval record.

## 3. Limitations / Recommendations

- Custom UDP/TCP resolver does not implement EDNS0, DNSSEC validation, DNS-over-HTTPS/TLS, or full retry/backoff; it is suitable for L1 TXT verification only. For L2/production hardening, obtain approval to adopt a managed resolver (e.g. `DnsClient.NET`) or platform DNS API.
- Do not mark this report fully Passed until the pending production DNS/TLS runbook above is executed with evidence.

## L1.2 DNS/TLS Validation Status Addendum (2026-12-27)

- **Real DNS/TXT/TLS validation remains PENDING.** No staging/production short domain, authoritative DNS control, TXT token, TLS certificate/binding, or server access was provided in this environment; no pass is claimed and no test was simulated as real.
- Automated DNS tests remain green in the full L1.2 suite (162 unit tests include 9 `DnsTxtResolverTests` + 2 domain verification API tests; no regression).
- `scripts/Validate-TaraLinkDnsTls.ps1` remains ready for real staging validation (TXT `_tara-link.<domain>`, A/CNAME, TLS chain/SAN/expiry/protocol, HTTPS status, JSON output). `STAGING_DEPLOYMENT_PLAN.md` defines required owner inputs: staging domain, DNS zone/TTL access, TXT token after domain creation, certificate source/SAN, IIS/VIP binding, staging server/firewall access.
- Staging TLS validation steps: DNS TXT verify (`DnsTxt`) -> HTTPS binding with valid certificate -> redirect test over HTTPS -> disabled domain test -> invalid Host test -> verify `/health/*` and `/metrics` only on management network (not exposed publicly). Use internal/private management path for healthy checks; do not make health details public to make a test pass.
- Trusted proxy topology must be configured per `TRUSTED_PROXY_GUIDE.md` before HTTPS validation if IIS/VIP/Cloudflare terminates TLS and forwards headers; resolve client IP correctly and block direct origin bypass.
- Trusted proxy/TLS/Cloudflare configuration should be validated with the real chain in staging; store JSON evidence in `artifacts/dns-tls-*.json` and attach to release approval record.
