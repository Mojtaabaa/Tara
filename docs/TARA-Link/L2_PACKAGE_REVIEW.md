# L2 Package Review & Dependency Gate (D-04)

> Date: 2026-12-28  
> Scope: package candidates approved for review in `L2_DECISION_REVIEW.md` D-04 plus Redis client reuse.

## 1. Candidate Review

| Package | Selected Version | License | Used By | Runtime / .NET 10 Compatibility | Maintenance Status | Decision |
| --- | --- | --- | --- | --- | --- | --- |
| `QRCoder` | `1.10.0` | MIT | `TARA.Persistence` (runtime QR matrix only) | net8.0 target compatible with net10.0; only pure-managed `QRCodeGenerator` API is used. Package metadata lists `System.Drawing.Common 8.0.34` for net8 target; TARA renderer does not call System.Drawing APIs (custom PNG/SVG renderer) | Latest stable 1.10.x on NuGet at review time; active library | **Approved** |
| `ZXing.Net` | `0.16.11` | Apache-2.0 | `TARA.UnitTests` only | net9.0/netstandard targets compatible with net10.0 | Latest stable 0.16.x; active decoder | **Approved test-only** (no runtime need) |
| `ClosedXML` | `0.105.1` | MIT | `TARA.Persistence` (XLSX import/export and analytics export) | netstandard2.0/2.1 compatible with net10.0 | Latest stable 0.105.x; active library | **Approved** |
| `StackExchange.Redis` | `2.8.31` | MIT | Already central version; added reference to `TARA.Persistence` and `TARA.LinkResolver` | net10.0 used by existing `TARA.Gateway`; no new package version | Existing approved dependency | **Reused (no version bump)** |

## 2. Transitive Dependency / Formulae Review

- `ClosedXML 0.105.1` brings `ClosedXML.Parser`, `DocumentFormat.OpenXml [3.1.1,4.0.0)`, `ExcelNumberFormat`, `RBush.Signed`, `SixLabors.Fonts [1.0.0,3.0.0)` and BCL support packages. No macros or external link evaluation are used; import rejects formula cells and limits file size/rows; export writes values as text with formula-injection sanitization.
- `QRCoder` pulls `System.Drawing.Common` on its net8 target; no `System.Drawing` usage, no GDI+/libgdiplus requirement in TARA code paths. PNG/SVG generation and PNG logo decode/composition are pure managed C# (custom zlib/CRC PNG encoder/decoder).
- `ZXing.Net` is test-only to verify real QR decoding of generated PNGs (including color/size/logo variants); it is not shipped in runtime projects.
- No package with copyleft license or known advisory was added.

## 3. Security / Vulnerability Checks

Executed after adding packages and updating lock files:

```text
dotnet restore TARA.slnx
dotnet list TARA.slnx package --vulnerable --include-transitive
```

Result: **No vulnerable packages** reported across all 20 TARA projects (including new
`QRCoder`, `ZXing.Net`, `ClosedXML`, and their transitive dependencies). Lock files updated in:
`TARA.Persistence`, `TARA.Management.API`, `TARA.LinkResolver`, `TARA.Proxy.Host`,
`TARA.UnitTests`, `TARA.Proxy.IntegrationTests`.

## 4. Package Gate Conclusion

- D-04 package gate: **Passed** for selected versions; central version pinning retained in
  `Directory.Packages.props`; lock files committed on L2 branch.
- New packages are never required for normal Link redirect path; QR/Excel operations are
  bounded management features behind default-off feature flags (`Tara:Link:Qr:Enabled`,
  `Tara:Link:Bulk:Enabled`) where applicable.
