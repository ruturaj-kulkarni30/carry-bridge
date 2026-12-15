# Validation results

## Local Windows SQL update — 25 November 2026

Development configuration now selects .\SQLEXPRESS with Windows Authentication. Docker Compose, the example database-password file and the Docker launch task were removed. Existing Docker databases/volumes and the user's PC are untouched. Setup and privacy documentation now describe a native Windows service.

Rebuilt the API/test projects successfully and ran 8 automated tests: 8 passed, 0 failed. The added test parses the development connection string and verifies the SQLEXPRESS target, CarryBridge database, integrated authentication and absence of SQL username/password. Tests still use an in-memory provider, not a live Windows SQL instance.

Actual SQL Server installation, Windows Authentication, SQL persistence and real Google sign-in must still be checked on your Windows PC. The authoring host is Linux and cannot verify that integration. Frontend source and dependency versions were not changed; historical build/audit results below are not a new security audit.

## Original validation — 17 November 2026

## Passed in authoring environment

- Node 24.22.1: npm installation, TypeScript strict check and Vite 7.3.8 production build.
- .NET SDK 10.0.404: backend build, 0 errors / 0 warnings.
- Automated tests: 7 passed, 0 failed. Tests cover anonymous profile/export/deletion rejection, missing CSRF rejection, valid CSRF reaching the unconfigured-login handler, secure antiforgery cookie issuance and unknown API routing. Test-only EF InMemory provider used; no real SQL or Google tokens involved.
- `dotnet list backend/CarryBridge.Api/CarryBridge.Api.csproj package --vulnerable --include-transitive`: no known vulnerable backend packages reported by configured NuGet source at scan time.
- `npm audit --omit=dev`: no known runtime dependency vulnerabilities reported at scan time.

## Known development dependency advisory

Full `npm audit` reports 4 high-severity entries arising from one picomatch advisory (GHSA-fc5q-39xc-vjpf), propagated through fdir, tinyglobby and Vite. The registry's latest picomatch was 4.0.7 and the advisory included that version. Vite was updated from 7.2.2 to 7.3.8 to address its other reported advisories. A forced downgrade was not applied.

This dependency is used in local build/watch tooling, not bundled into the customer browser app. This project does not run a Vite dev server. Still do not treat the full audit as clean: avoid untrusted build inputs, review the advisory, and update/retest when a compatible fix is available. Do not force-install an old vulnerable bundler just to make an audit summary smaller.

## Not verified here

- Native Windows SQL Server startup/authentication, SQL-specific table creation/collation, persistence, uniqueness/concurrency and deletion.
- Real Google redirect, consent, token validation and profile upsert with a configured OAuth client.
- Windows installation, certificate trust, F5 debugger integration and PowerShell smoke script.
- Interactive browser rendering/accessibility; responsive CSS and TypeScript were checked, but no browser visual QA was run.
- Production security, legal/privacy compliance or delivery-marketplace functionality.

Use docs/TEST-CHECKLIST.md on your PC. SQL Server and Google integration tests remain required before relying on this starter for real account data.
