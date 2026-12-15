# Privacy and security: development baseline, not compliance certification

## Stored data

SQL table Accounts: internal random ID; case-sensitive Google subject (unique); name; verified email; creation and latest sign-in timestamps. Google may include other profile claims in its signed response, but they are not persisted. No Google refresh/access/ID tokens are saved. The session cookie has the internal ID and framework authentication timestamps; it is encrypted/authenticated by ASP.NET Core Data Protection. Data export includes the Google subject too.

Only openid, email and profile are requested. No Gmail API permissions. The name is optional if Google does not supply it. The email is not an identity key. Account data is refreshed after successful sign-in; a concurrent first sign-in is handled using the subject's unique constraint.

## Implemented safeguards

- Authorization-code flow with PKCE, provider metadata, signature/issuer/audience/lifetime verification and middleware state/nonce/correlation protections.
- Secure HttpOnly host-only session cookie; SameSite=Lax; absolute one-hour validity; no browser localStorage tokens.
- Antiforgery validation on unsafe API operations, including login. No CORS enabled.
- Self-only content security policy, frame blocking, no-referrer and no-sniff headers, no analytics or remote fonts.
- Name/email/Google subject are not intentionally logged. Framework request/authentication/EF logs are suppressed to avoid leaking callback codes or SQL parameters. No sensitive-data logging. Revisit structured redacted diagnostics before production.
- Account deletion from the active database; data export; unique binary-collated provider subject; no email-based linking.
- Local SQL uses Windows Authentication, without an application database password. Keep network access disabled for this local-only instance; the application does not configure SQL protocols or firewall rules. HTTPS is used for the browser.

## Local-only limitations

- The API runs as your Windows user. The setup account has SQL administrator privileges to bootstrap a local development database; this is NOT production least privilege. Restrict the production application's identity to necessary database permissions. Encrypt=True is set with TrustServerCertificate=True for the local instance only; do not use the certificate trust bypass in production. Local database files are not automatically encrypted by this application; protect the host disk.
- .NET user-secrets is not an encrypted vault. Google credentials remain there. Limit access on your development PC and never share credentials or terminal output containing them.
- Local data remains until explicit deletion. The app does not implement automatic retention cleanup. No backup deletion is implemented. SQL transaction logs and backups may retain deleted information until their normal lifecycle expires.
- EnsureCreated initializes a NEW development database; it does not upgrade schemas. Use EF migrations and tested rollout/rollback procedures before extending a database containing valuable data.
- Signing out does not revoke copied cookies or other browser sessions. Add session revocation and recent-authentication requirements for sensitive actions before public launch.
- No claims of verified traveller identity, insured delivery or customs legality.
- Runtime intentionally refuses to start outside Development. Do not remove this gate merely to deploy.

## Required before public use

1. Identify controller/business, contact address and applicable jurisdictions. Publish a complete privacy notice with purposes, lawful bases, recipients/processors, retention periods, international transfers, rights and supervisory-authority complaint information. Google consent is not blanket GDPR consent to all processing.
2. Assess legal basis per purpose (including whether collecting a name is necessary); document minimisation, deletion requests, objection/correction procedures, and records of processing where required. Assess DPIA necessity rather than claiming one is always required.
3. Choose EU hosting where appropriate, processor contracts, subprocessors and any transfer safeguards. An EU region alone does not establish GDPR compliance; Google sign-in is an external service.
4. Define retention for inactive accounts, logs, sessions and backups. Implement cleanup and prevent restored backups from resurrecting erased accounts without controls.
5. Use managed secrets, least-privileged SQL identity, verified TLS, encryption at rest, protected persistent Data Protection keys, secure backups and incident/breach-response procedures.
6. Patch supported runtimes and dependencies; review dependency audits; test OIDC failure cases, session revocation, CSRF, authorization, account deletion/export and restore processes.
7. Review essential-cookie rules, accessible privacy controls, age eligibility and consent for any later nonessential tracking. No marketing consent is collected in this starter.
8. Have relevant privacy/security and legal specialists review before inviting real customers.

References:
- https://commission.europa.eu/law/law-topic/data-protection/reform/rules-business-and-organisations/principles-gdpr_en
- https://learn.microsoft.com/aspnet/core/security/authentication/configure-oidc-web-authentication
- https://learn.microsoft.com/aspnet/core/security/anti-request-forgery
- https://developers.google.com/identity/openid-connect/reference
