# P1-16 — Console (fa/en)

- **i18n:** `src/locales/fa.json`, `en.json` — default **fa**, RTL via theme language switcher
- **Auth:** login → `POST /api/v1/auth/login`, token in cookie `accessToken`
- **Proxy (dev):** Vite proxies `/api` → Management API `http://127.0.0.1:5116`
- **Pages:** Home, **Clusters** (list, create/edit/delete + publish for Admin), **Configuration** (active snapshot version)

```powershell
cd src\TARA.Management.API
$env:TARA_SANDBOX_ROOT = "C:\Projects\Tara\sandbox"
dotnet run --launch-profile http

cd src\TARA.Console
npm run dev
```

Sign in with dev users from [P1-15-rbac-audit.md](./P1-15-rbac-audit.md).