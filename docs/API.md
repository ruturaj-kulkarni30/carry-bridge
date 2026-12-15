# API contract (v1)

Base URL: https://localhost:7243/api/v1. JSON properties use camelCase except the downloadable export, which preserves entity property names.

| Method | Path | Authentication | Result |
|---|---|---|---|
| GET | /status | Public | googleConfigured, environment |
| GET | /auth/csrf | Public | token; sets HttpOnly antiforgery cookie |
| POST | /auth/google | CSRF | Browser redirect to Google, or 503 if unconfigured |
| POST | /auth/logout | Session + CSRF | 204 |
| GET | /me | Session | id, name, email, createdAt, lastLoginAt |
| GET | /me/export | Session | JSON attachment containing all stored account columns |
| DELETE | /me | Session + CSRF | Deletes current account and clears session; 204 |

OpenAPI document: https://localhost:7243/openapi/v1.json (local only). It is JSON, not Swagger UI. Antiforgery header requirements are documented here; middleware requirements are not automatically inferred in OpenAPI.

Acquire /auth/csrf and send its token as X-CSRF-TOKEN on mutations, along with the cookie. The Google login HTML form instead uses __RequestVerificationToken. Acquire a new token after sign-in/out; tokens are identity-bound. All routes are same-origin. No permissive CORS or browser token storage.

401 = no valid session; 400 = invalid CSRF; 429 = login limit; 500 = dependency/request failure. Invalid Google sign-in redirects to /?authError=1 without exposing provider exception details. Unknown /api routes return 404.

## Mobile extension

The versioned resource routes and SQL model are reusable, but browser cookies are NOT a finished native-mobile authentication implementation. Add an appropriate OAuth/OIDC authorization server or managed identity provider, separate public native client registration, system-browser authorization code + PKCE, app redirects, API audience/scopes, JWT bearer validation and secure mobile token storage. Do not ship this Google web client secret inside a mobile app. Do not accept arbitrary Google access tokens as your own API tokens. Decide refresh/revocation policy before implementing mobile authentication.

## Current boundaries

Single API process, one Google identity per account, no linking by email, no passwords, no roles, no shipments, no payments, no public deployment. Sign-out clears this browser's cookie, not Google's session or another browser's session. Deleting an account invalidates its sessions on the next request because account existence is checked. A stolen copied cookie is not individually revocable until expiry/deletion; production needs a server-side session store/revocation policy.
