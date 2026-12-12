# Environment & Tooling Gotchas

Facts learned the hard way on this machine/stack. Read before diagnosing
"impossible" behavior — several of these silently invalidate debugging
assumptions.

## Containers (Aspire stack)

- Container runtime is **Podman**; `docker` is not on PATH.
- Postgres access: `podman exec <postgres-container> sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" psql -U "$POSTGRES_USER" -d <db> -c "..."'` — creds come from the container env, never print them. PowerShell→sh quoting: SQL single quotes = `''`.
- Marten table names are `mt_doc_<shorttypename-lowercase>` (e.g. `mt_doc_adminentity`) — NOT namespace-qualified.
- Postgres timestamptz truncates sub-microsecond precision — never compare lease/deadline timestamps for equality; compare ownership tokens or ranges.
- Marten stores enums as JSON numbers inside document data.
- RabbitMQ: queue `message_stats.publish` does NOT count messages routed via the queue's exchange (send topology) — use `deliver`/`ack` to detect consumption. Broker creds are randomized per stack run: `podman exec <rabbitmq-container> env | grep RABBITMQ_DEFAULT` (the management port remaps too).

## Blazor routing / payloads

- **Dots in route segments break Blazor last-segment routing** — emails go in
  the QUERY string, never the route (`/login/otc?email=...`).

## Terminal / build

- Services running from `dotnet run`/`dotnet watch` lock their bin DLLs —
  builds fail with MSB3027 while the stack is up. Validate a compile with
  `dotnet build <proj> -o .\artifacts\verify-<name>` and delete the folder
  after.
- Running ad-hoc `dotnet run file.cs` syntax tests from the workspace root
  triggers a full workspace project build — run them from an isolated dir.

## Git hooks

- Hooks (AI-tools sync) fire from CLI git operations only. Visual Studio,
  Rider and some VS Code git operations bypass them — after an IDE-driven
  branch switch that touched `.ai/`, run `.ai\sync-ai-tools.cmd` manually.

## NuGet

- Global package cache lives at `E:\Cache\Nuget\packages` (not the user
  profile). After re-packing a snowcoreBlog.* package at the SAME version,
  `Remove-Item E:\Cache\Nuget\packages\snowcoreblog.*` or restore serves the
  stale nupkg.
