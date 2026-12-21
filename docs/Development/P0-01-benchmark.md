# P0-01 — YARP PoC benchmark and evidence log

| Field | Value |
|-------|--------|
| Backlog ID | P0-01 |
| Test cases | TC-P0-01 (YARP leg; ARR deferred), TC-P0-02 (smoke) |
| Build | `dotnet build TARA.slnx -c Release` — **موفق** (0 warning, 0 error) |
| Date (UTC) | 2025-12-21 (اجرای محلی dev) |

## Build

```powershell
dotnet build C:\Projects\Tara\TARA.slnx -c Release
```

## Functional smoke results

| Scenario | Expected | Actual | Pass |
|----------|----------|--------|------|
| Host route `api-a.local` → mock-1 | JSON `instanceId=mock-1` | `mock-1` | **بله** |
| Path `/service-b/*` → mock-2 | `instanceId=mock-2` | `mock-2` | **بله** |
| RR `/lb/rr/api/ping` | هر دو instance در تکرار | `mock-1,mock-2` متناوب | **بله** |
| همه مقصدها ناسالم (health=503) | HTTP **503** | **503** با `HealthyAndUnknown` | **بله** |
| توقف کامل backend | 503 ترجیحی / بدون panic | **502** (اتصال قطع) | **ثبت شد** — P0-02 |
| Proxy `/health/live` | 200 | 200 | **بله** |

## نکته سیاست سلامت YARP

پیش‌فرض YARP 2.3: `HealthyOrPanic` — در نبود مقصد سالم ترافیک را باز هم هدایت می‌کند. PoC و هدف TARA: `AvailableDestinationsPolicy: HealthyAndUnknown`. استثنای **Unknown** هنوز در P1-06 با policy سفارشی بسته می‌شود (SRS).

## ARR comparison

**معوق** روی Windows Server 2022 — `docs/ADR/ADR-P0-01-yarp-vs-arr.md`.

## Environment

- OS: Windows 10 19045 (dev)
- .NET SDK: 10.0.202
- Yarp.ReverseProxy: 2.3.0