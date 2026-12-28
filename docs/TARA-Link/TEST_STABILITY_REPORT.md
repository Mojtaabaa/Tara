# Test Stability Report - TARA Link 1.0.0-rc.1

> Date: 2026-12-28
> Scope: investigation of reported flaky tests (QR decode, 100ms loopback timeout) plus any additional instability discovered while re-running full solution tests.
> Frozen RC.1 source was not modified; findings/recommended fixes target next RC version (`1.0.0-rc.2`) after owner approval/version bump + changelog.

## 1. Environment & Commands

- Windows host, .NET 10.0.6 (Linux/Windows build Release), SQL Server LocalDB, 4 logical CPUs, xUnit + `WebApplicationFactory` in-memory/LocalDB test hosts.
- Isolated: `dotnet test tests\TARA.UnitTests\TARA.UnitTests.csproj -c Release --no-build --filter "FullyQualifiedName~<test>"`
- Full solution: `dotnet test TARA.slnx -c Release --no-build --verbosity minimal` (runs Unit/Proxy/PoC test projects in parallel).
- Diagnostic temporary test harness (QR loop) was created only outside frozen commits and removed; `git status` clean; no RC.1 files modified.

## 2. QR Decode Test (`LinkL2QrAndBulkTests.Qr_render_png_svg_logo_templates_bulk_zip_and_permissions`)

### Observed Failures
- Full solution runs (frozen code lineage): failed once at line 46 / once at line 69, `DecodeQr`: `Assert.NotNull()` at line 345 (`QRCodeReader().decode(bitmap)` returned null), while HTTP status 200 and PNG content returned.
- Isolated repeated runs: **19 passed / 1 failed / 20 runs** (5% observed per test run; each run generates a random GUID host/URL).
- Diagnostic loop (same renderer/decoder parameters as test: size 512, fg `#112233`, bg `#FFFFFF`, ECC M, quietZone 4): **2 failures / 400 URLs** and **3 failures / 400 URLs** (0.5–0.75% per URL). Each test invocation decodes 4 PNG variants, explaining higher per-test run rate.

### Root Cause (Identified)
1. The test encodes a **random** GUID host URL each run (`https://qr-<guid>.example.test/qr-link`), so the QR data mask/module pattern varies. The renderer output is deterministic for a given URL/size.
2. Saved failing URLs reproduce deterministically at size 512 (valid QR matrices: raw 45x45 v5 / 41x41 v4; `TrimQuietZone` returns valid 37x37/33x33 symbols; PNG parses to 512x512 RGBA).
3. Matrix/scaling inspection of `LinkQrImageRenderer.BuildPng`:
   - It maps each pixel to a module with integer division `px * total / width` and `py * total / height` (`total = modules + quiet*2`).
   - When requested PNG size is not an integer multiple of `total` (e.g., `512 / 45 = 11.377`), module widths/heights alternate between 11 and 12 pixels (uneven pixel scaling/phase across the symbol).
   - ZXing decoder then fails on a small fraction of data masks/versions (not color: black `#000000` fails identically at size 512; `GlobalHistogramBinarizer` and `TRY_HARDER` also fail).
4. Fixed-URL reproduction: same failing URL renders/decodes OK at size **513** (4/5 samples) and `ECC Q` (4/5 samples; 1/5 failed at 513 but OK with ECC Q), while 512 fails consistently; size 640 mixed (3/5 OK). This confirms content/size-dependent sampling interaction rather than a single bad URL.
5. SVG output uses crisp vector `viewBox`/`shape-rendering="crispEdges"` and is unaffected.

### Assessment / Impact
- **Product finding (Medium/Low):** `1.0.0-rc.1` QR **PNG** renderer can rarely produce an image that ZXing-type decoders cannot scan for certain `(URL content/mask, requested pixel size)` combinations where `size % (modules+quiet*2) != 0` (observed ~0.5–0.75% random URLs at 512px in diagnostic; real phone scanners may differ and usually tolerate non-integer modules, but flakiness/regression risk is real).
- **Test finding:** Test uses random URL per run and asserts decode success only, making failure intermittent and non-reproducible.

### Disposition
- **Open Finding `RC1-TS-01`** for `1.0.0-rc.2` (not fixed in frozen RC.1). Recommended: render PNG at integer module size (`modulePx = max(1, floor(size / total))`, canvas = `modulePx * total` centered/padded or exact multiples, ensure quiet zone ≥4 modules); add fixed deterministic regression URLs (including known failing v5/v4 samples) + multi-size/ECC sweep and random-seed test; verify with ZXing and (ideally) another decoder. No test skip/deletion; test may be made deterministic as part of rc.2 fix.
- Product workaround for users if needed before rc.2: scan SVG or PNG sizes that are exact multiples / larger canvas; operational doc note only.

## 3. 100ms Loopback Timeout Test (`LinkL3HealthProbeTests.Probe_to_loopback_server_respects_private_allowlist_status_size_and_timeout`)

### Observed Failures
- Full solution run: failed once at line 145 `Assert.False(timeout.Success)` (timeout probe unexpectedly returned success/200), while all isolated runs passed.
- Isolated repeated runs: **20 passed / 0 failed / 20 runs**.
- Under CPU stress (4 busy Node processes + host): **10 passed / 0 failed / 10 runs**.

### Root Cause (Identified, Test-Only)
- Test server `LoopbackHttpServer` handles requests with a threadpool `Task.Run` callback that calls synchronous `Thread.Sleep(500)` before writing HTTP 200.
- `LinkDestinationProbeRunner.ProbeAsync` uses `CancellationTokenSource.CancelAfter(policy.TimeoutMs)` with test `timeoutMs=100` before `HttpClient.SendAsync`.
- Under full parallel solution test load (multiple WebApplicationFactory hosts/SQL LocalDB tests/threadpool contention), both the 500ms response completion and the 100ms timer callback depend on threadpool/timer scheduling. If response write completes before the cancellation callback is observed by `SendAsync`, the probe legitimately returns `Success=true`; the test's narrow 100ms-vs-500ms margin does not hold under scheduling delay. No product-side timeout bug reproduced in 30/30 isolated/stress executions; isolated timeout other cases pass.
- Failure is consistent with load-dependent timer/scheduling delay rather than a wrong expectation of product timeout logic.

### Disposition
- **Open Finding `RC1-TS-02`** (Low/Test-only) for `1.0.0-rc.2` test hardening: replace synchronous `Thread.Sleep` with async delayed response or hold request open via `TaskCompletionSource` until cancellation/timeout; increase response-vs-timeout separation (e.g., open-ended server response with a clear timeout window) while strictly asserting timeout failure; optionally isolate timing-sensitive tests from full parallel run. No product change required unless Staging reveals probe timeout issues; no test skipped/relaxed in RC.1.

## 4. Additional Flake Discovered: Notification Test (`LinkL4ApiTests.Notifications_use_honest_test_double_with_dedup_cooldown_and_validation`)

### Observed Failures
- Full solution run (current mission): failed 1/6 runs at line 730 `Assert.All`: expected `"Simulated"`, actual `"Pending"` for 1 of 2 recipient notifications.
- Isolated repeated runs: 1 failed / 30 runs (first 10: 1 fail; next 20: 0 fail = 3.3% observed).

### Root Cause (Identified, Test-Only)
- Test polls `link-notifications?ruleId=...` and exits wait loop on `notifications.Any(n => n.Status == "Simulated")`.
- Worker processes due notification rows sequentially. When the first recipient row becomes `Simulated`, the second row is still `Pending`; assertion `Assert.All(... Status=="Simulated")` races worker processing.
- Product behavior is correct (both rows eventually processed; test double status distinct from `Sent`).

### Disposition
- **Open Finding `RC1-TS-03`** (Low/Test-only) for `1.0.0-rc.2`: poll until notifications count == expected recipients (2) AND all statuses are terminal/Simulated (or until worker no pending rows for rule) with deadline; assert no `Sent`; no product change needed; no skip/relaxed assertion.

## 5. Aggregate Full Solution Test Stability

| Run Set | Runs | Pass (217/217) | Failure(s) | Failing Test |
| --- | --- | --- | --- | --- |
| RC phase (same frozen code, before freeze mission; `FINAL_BUILD_REPORT.md`) | 3 | 1 | 2 | QR decode (run 1); L3 loopback timeout (run 2) |
| RC.1 freeze mission full solution repeats | 6 | 5 | 1 | Notification polling race (notification test) |
| **Combined full solution runs of frozen code lineage** | **9** | **6** | **3 (33% run failure)** | Each run at most 1 test failed (216/217); different timing/random-sensitive test each time |
| Proxy/PoC projects every full run | 9 | 9 | 0 | Proxy 33 pass+1skip; PoC 3 pass+2skip |
| QR isolated repeats | 20 | 19 | 1 | QR decode |
| Probe isolated repeats + CPU stress | 30 | 30 | 0 | — (failed only under full parallel suite load) |
| Notification isolated repeats | 30 | 29 | 1 | Notification pending race |

### Conditions & Evidence Notes
- Full solution `dotnet test TARA.slnx` runs three test projects in parallel and xUnit runs many test classes concurrently, including multiple `WebApplicationFactory` hosts + LocalDB; this increases CPU/threadpool/timer scheduling pressure on this 4-logical-CPU host.
- Every failure was a single test inside Unit project (216/217); rerun of isolated test and subsequent full runs passed. No assertion was removed, no test skipped, no artificial timeout increase applied in RC.1.
- QR failure is not merely load-induced (deterministic data/size renderer issue); probe/notification failures are load/timing-sensitive test races.
- Severity for Staging/Release quality gate: **Medium test-stability risk** for CI gating; product risk limited to rare QR PNG scanning edge case (`RC1-TS-01`) and no product defect found for probe/notification flake.

## 6. Recommendations Before Staging Qualification / Next RC

1. Create `1.0.0-rc.2` (version bump + changelog) containing:
   - QR renderer integer scaling fix + deterministic known-failing URL/multi-size regression tests + random-seed sweep (`RC1-TS-01`).
   - Probe timeout test async server delay / deterministic cancellation gate (`RC1-TS-02`).
   - Notification test wait-for-all-terminal condition (`RC1-TS-03`).
2. Until rc.2 is available and approved, Staging functional validation may use frozen `1.0.0-rc.1` only with owner awareness of Open Findings and by recording/retrying any flake with evidence; do not claim deterministic CI gate.
3. Keep full solution test runs and isolated test repeats in Staging/CI evidence; track failure rate per run; do not hide/skip failures.
4. No RC.1 package/source change was made during this investigation.
