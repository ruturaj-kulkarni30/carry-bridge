# Acceptance tests on your PC

Use test Google accounts only. Never bypass Google token checks to create a fake login.

1. Confirm the Windows service SQL Server (SQLEXPRESS) is running, build frontend and start API under the Windows user added during SQL setup. /api/v1/status returns 200 and correct configuration state.
2. Logged out: /api/v1/me and /api/v1/me/export return 401, not login HTML. Unknown API route returns 404.
3. Run scripts/smoke.ps1. It checks these public/anonymous responses and rejection of missing CSRF on login.
4. Configure Google. Click Continue with Google; complete consent and return to same local HTTPS origin. Name and email appear; one row exists in Accounts.
5. Sign out; /me returns 401. Sign in again: same database ID and one row; LastLoginAt changes.
6. Cancel Google sign-in: generic error on home page, no database profile for a first-time cancelled user. Restart and retry after correcting redirect configuration.
7. Export JSON and compare every column against your row. Test a second account: it cannot access/export/delete the first account. There is no route accepting another account ID.
8. In browser developer tools, inspect cookie Secure, HttpOnly and SameSite flags. Check no identity/token data in localStorage, URLs after callback, or console. Do not share callback URLs/screenshots.
9. A DELETE /api/v1/me without CSRF must not delete anything. Use the UI confirmation to delete with valid CSRF; row disappears and /me returns 401. Another previously signed-in browser must be rejected on its next request. A subsequent Google sign-in creates a new ID.
10. Stop SQL: account operations fail, no fabricated success. Restart SQL and API; retained rows are available.
11. Keyboard-test sign-in, privacy toggle and deletion confirmation; check mobile-width layout and visible error/loading states.

Validation performed in the authoring environment is recorded in VALIDATION.md. Passing static/build checks does not replace Google + SQL integration testing.
