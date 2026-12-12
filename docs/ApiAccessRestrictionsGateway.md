# API Access Restrictions — Gateway Middleware

How the YARP ingress enforces per-rule access restrictions. Read this before
changing `ApiAccessRestrictionMiddleware`, the snapshot refresh pipeline, or
any rule/template CRUD endpoint that publishes invalidations.

## Architecture

- `snowcoreBlog.Backend/Shared/Gateway.Middleware/Middleware/ApiAccessRestrictionMiddleware.cs`
  runs INSIDE the gateway web app (`AspireYarpGateway`) between
  `UseAuthorization()` and `MapReverseProxy()` — wired in
  `YarpResourceExtensions.BuildYarpWebApplicationAsync()` via
  `builder.Services.AddApiAccessRestrictionMiddleware(config)` +
  `app.UseApiAccessRestrictionMiddleware()`. Evaluation is LOCAL (in-memory
  snapshot) — no per-request HTTP hop to the ApiAccessRestrictions service.
- The evaluation seams live in the ApiAccessRestrictions service under
  `Shared/Services/ApiAccessRestrictions/GatewayIntegration/`:
  `IApiAccessRestrictionsSnapshotRefresher` (`ApiAccessRestrictionsSnapshotRefresher`),
  the volatile `ApiAccessRestrictionsSnapshotStore` (atomic DTO + compiled
  snapshot swap; `CompiledApiAccessRestrictionsSnapshot.RulesById` dictionary),
  `ILocalApiAccessRestrictionsEvaluator` + `LocalApiAccessRestrictionsEvaluator`,
  and the recall stores (`RedisApiAccessRecallStore` / `NoOpApiAccessRecallStore`
  when no `IConnectionMultiplexer` is registered).
- `Gateway.Middleware` ProjectReferences the full ApiAccessRestrictions
  service for exactly these implementations — it is the one sanctioned
  exception to the "consume cross-service code as packages" rule.

## Request flow

1. **Recall check first**: heavy signals (geo enrichment) run in the
   background via `IApiAccessBackgroundEnrichment` on
   `Response.OnCompleted`; a denial is written to `IApiAccessRecallStore`
   (Redis hash keyed by client id — `u:{sub}` else `ip:{ip}`, TTL
   `RecallTimeToLive`, 15 min) and enforced on the client's NEXT request.
2. **Local evaluation** against the compiled snapshot. Denials use content
   negotiation: `Accept: text/html` → 302 to `{DeniedPagePath}?reason&ruleId`
   (frontend page `snowcoreBlog.Frontend/Host/Components/AccessDenied.razor`
   at `/app/access-denied`); API clients get the response template's
   `StatusCode`/`ContentType`/`BodyJson`. `RequireCaptcha` → always 403 +
   `X-Access-Restriction-Action: require-captcha` (no redirect);
   `AllowWithWarning` → `X-Access-Restriction-Warning` header, request passes.
3. **Options** bind from section `ApiAccessRestriction`
   (`ApiAccessRestrictionMiddlewareOptions`): `CountryHeaderName`
   (`X-Country-Code`), `DeniedPagePath`, `ExcludedPathPrefixes`
   (health/alive/`/api/access`/denied page — prevents redirect loops),
   `FailOpen` (default `true`), `RecallTimeToLive`.

## Snapshot invalidation

- Every rule/template CRUD endpoint in ApiAccessRestrictions publishes
  `ApiAccessRestrictionsChanged` (MassTransit; contract in
  `AspireYarpGateway.Core`).
- Gateway consumer `Features/ApiAccessRestrictionsChangedConsumer` calls
  `IApiAccessRestrictionsSnapshotRefresher.RefreshAsync()`.
- A TickerQ cron job (`GatewayIntegration/ApiAccessRestrictionsSnapshotRefreshJob`,
  seeded via `MapTicker<T>().WithCron(...)`, every 30 s) is the fallback
  refresher. Between gateway start and the first refresh/cron tick the
  snapshot is empty — fail-open lets everything through (accepted warm-up
  gap).
- The ingress needs `.WithReference(cache).WaitFor(cache)` in the root
  `Program.cs`; the gateway registers its Redis client only when the
  connection string is present.

## Failure policy (fail-open)

The ENTIRE restriction region is one outer try/catch: any error (recall
lookup, snapshot access, evaluation, denial application, `OnStarting`
registration) triggers `Response.Clear()` (wipes partial 302/403/`Location`/
`X-Access-Restriction-*` artifacts and pending `OnStarting` callbacks) and
lets the request through. Guards: response `HasStarted` → log + return (a
started response cannot be unwound); `FailOpen = false` → 503;
`RequestAborted` OperationCanceledException → rethrow. Only the recall lookup
has a granular inner catch (log + continue to evaluation).

## Gotchas

- PublicApi snapshot DTOs are init-only records — tests must build them with
  `with` expressions, not `Action<T>` mutation lambdas (CS8852).
- Recall-store clientId changes identity mid-session (login adds `sub`):
  recall entries written under the IP clientId do not apply to the
  authenticated one.
