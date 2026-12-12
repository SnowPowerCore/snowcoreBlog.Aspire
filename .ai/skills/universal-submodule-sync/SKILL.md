---
name: universal-submodule-sync
description: >-
  Procedural workflow for changing snowcoreBlog.Universal shared-kernel and
  PublicApi code across the Backend, Frontend and Console repos. Use when:
  adding or editing DTOs, endpoint contracts, enums, constants or RefIt
  interface sources under snowcoreBlog.Universal/PublicApi,
  snowcoreBlog.Universal/ServiceDefaults or
  snowcoreBlog.Universal/UniversalModules, or when asked to mirror/sync
  Universal between the consumer repos. Covers edit-once-in-Backend, compile,
  commit+push on release, pull-based sync into Frontend/Console, submodule
  pointer bumps, and the local NuGet feed repack for packed Universal
  projects.
scope: project
---

# Universal Submodule Sync

Use this skill to change `snowcoreBlog.Universal` code once and propagate it
through git — never by copying generated C# between repos.

## When to Invoke

- Any edit to files under a `snowcoreBlog.Universal/` checkout inside
  `snowcoreBlog.Backend`, `snowcoreBlog.Frontend` or `snowcoreBlog.Console`:
  PublicApi DTOs, endpoint contracts, RefIt interface sources
  (`PublicApi/Api/*`), enums, constants, ServiceDefaults, UniversalModules.
- A new or changed backend endpoint whose contracts/DTOs live in
  `snowcoreBlog.Universal/PublicApi` — run this BEFORE the endpoint work, so
  `fastendpoints-endpoints` and `frontend-api-clients` compile against landed
  contracts.
- Requests to "mirror Universal", "sync Universal", or "propagate
  Universal/PublicApi to the other repos".

## When NOT to Invoke

- Backend-only shared code (`Shared/Shared.Core`, `Shared/<Service>.Core`,
  `Shared/Infrastructure`) — it lives in the Backend repo proper and is
  NuGet-packed from there; only git-flow propagation rule 6 (version bump +
  re-pack) applies, no Universal submodule is involved.
- Feature work inside one consumer repo that touches no Universal file —
  work normally, no submodule dance.
- Frontend consumption wiring after contracts already landed (RefIt managers,
  Apizr registration, Fusion) — use the `frontend-api-clients` skill.

## Background: how Universal is embedded here

`snowcoreBlog.Universal` is ONE git repo (`SnowPowerCore/snowcoreBlog.Universal`)
with a single branch, `release` — there is no `main`. It is embedded as a git
submodule inside all three consumer repos
(`snowcoreBlog.Backend/snowcoreBlog.Universal`, `snowcoreBlog.Frontend/snowcoreBlog.Universal`,
`snowcoreBlog.Console/snowcoreBlog.Universal`), and each consumer solution
includes Universal projects by relative path (Backend.sln, Frontend.sln and
Console.sln all reference e.g. `snowcoreBlog.Universal\PublicApi\snowcoreBlog.PublicApi.csproj`),
so every consumer compiles its own checkout. The standalone sibling clone at
`..\snowcoreBlog.Universal` (outside the Aspire root) is not referenced by any
solution in the stack — never edit it as part of a change.

Because it is one repo with three submodule pins, "mirroring" means git
operations: edit once, push once, pull everywhere. Hand-copying generated C#
into the other checkouts is the exact failure mode this skill replaces: the
same class lands as three independent working-tree changes, the AI session's
recorded changes fill up with duplicates, and the next `git pull` in that
checkout conflicts with the hand-made edits.

Backend is the contract owner — every Universal commit originates from the
Backend checkout. The backend microservices additionally consume
`snowcoreBlog.PublicApi`, `snowcoreBlog.ServiceDefaults` and
`snowcoreBlog.ApplicationLaunch(.Implementations)` as NuGet packages from
`..\..\local-nuget-feed`, so when one of those packed projects changes, the
repack cycle (version bump + pack + cache clear) must run after the push;
Frontend and Console just pull and rebuild (ProjectReference via their sln).

Pointer bookkeeping: each consumer repo pins a Universal SHA, and the root
Aspire repo pins each consumer repo's SHA. A complete change updates all these
pins in the same changeset (git-flow propagation rules 1–2 and 6).

## 6 Ordered Steps

### Step 1 — Edit once, in Backend's Universal checkout only

Repo-relative path (from the Aspire root): `snowcoreBlog.Backend/snowcoreBlog.Universal/`

Preconditions before editing:
```powershell
git -C snowcoreBlog.Backend/snowcoreBlog.Universal branch --show-current   # must print: release
git -C snowcoreBlog.Backend/snowcoreBlog.Universal status --short          # must be clean
```
If HEAD is detached (common after `git submodule update`), re-attach first:
`git -C snowcoreBlog.Backend/snowcoreBlog.Universal switch release`.

Key invariants:
- All new/modified Universal files are created in this checkout and ONLY in
  this checkout. `git status --short` inside the Frontend and Console
  Universal checkouts must stay clean through this whole step.

### Step 2 — Compile within Universal

```powershell
dotnet build snowcoreBlog.Universal/snowcoreBlog.Universal.sln   # run from snowcoreBlog.Backend/
```
For DTO/contract-only changes, building just the touched project is enough:
`dotnet build snowcoreBlog.Universal/PublicApi/snowcoreBlog.PublicApi.csproj`.

Key invariant: zero errors before any commit. Universal has its own sln with
all 15 projects (PublicApi, ServiceDefaults, UniversalModules + Implementations)
— it compiles standalone, without any consumer repo.

### Step 3 — Commit and push from that checkout, on `release`

```powershell
git -C snowcoreBlog.Backend/snowcoreBlog.Universal add <paths>
git -C snowcoreBlog.Backend/snowcoreBlog.Universal commit -m "<message>"
git -C snowcoreBlog.Backend/snowcoreBlog.Universal pull --rebase origin release   # pick up anything landed meanwhile
git -C snowcoreBlog.Backend/snowcoreBlog.Universal push origin release
```

Key invariant: after the push,
`git -C snowcoreBlog.Backend/snowcoreBlog.Universal rev-parse HEAD` equals
`rev-parse origin/release`. The push happens BEFORE any consumer pull — never
commit in a consumer checkout and push from there.

### Step 4 — Pull into Frontend and Console Universal checkouts

```powershell
git -C snowcoreBlog.Frontend/snowcoreBlog.Universal pull --ff-only origin release
git -C snowcoreBlog.Console/snowcoreBlog.Universal  pull --ff-only origin release
```

If a consumer checkout is DIRTY (uncommitted modifications — typically the
legacy hand-copied duplicates of the code just pushed):
1. Inspect `git -C <checkout> status --short` and confirm every modified or
   untracked path is superseded by the pushed commit (same types, now with
   the canonical content).
2. Discard by explicit path — never a blanket clean:
   ```powershell
   git -C <checkout> restore .
   git -C <checkout> clean -fd -- <duplicated paths>
   ```
3. Re-run the `pull --ff-only`.
If any local change is NOT superseded by the pushed commit, stop and ask the
developer — it is unrelated work.

Then prove each consumer compiles with its own pulled copy:
```powershell
dotnet build snowcoreBlog.Frontend/snowcoreBlog.Frontend.sln
dotnet build snowcoreBlog.Console/snowcoreBlog.Console.sln
```

Key invariant: after this step both consumer Universal checkouts are clean and
HEAD equals the pushed SHA. (If PublicApi contracts changed, the frontend may
also need RefIt regeneration — see the `frontend-api-clients` skill.)

### Step 5 — Pointer bumps in the three consumer repos

```powershell
git -C snowcoreBlog.Backend add snowcoreBlog.Universal
git -C snowcoreBlog.Frontend add snowcoreBlog.Universal
git -C snowcoreBlog.Console  add snowcoreBlog.Universal
# commit each on its working branch (main)
```

Key invariant: `git submodule status` in all three consumer repos shows no `+`
in front of `snowcoreBlog.Universal`. An unbumped pin means the next
`git submodule update --init` silently reverts the consumer to the old
Universal.

### Step 6 — Root Aspire repo pointers + local NuGet repack when packed projects changed

Always (root pins the three consumer repos):
```powershell
git -C . add snowcoreBlog.Backend snowcoreBlog.Frontend snowcoreBlog.Console
```

Only when `PublicApi`, `ServiceDefaults` or `ApplicationLaunch(.Implementations)`
changed (these are NuGet-packed for backend microservices):
1. Bump the `$Version` default in `snowcoreBlog.Backend/pack-shared-packages.ps1`
   AND the matching `PackageVersion` entries in the root `Directory.Packages.props`
   (`snowcoreBlog.PublicApi`, `snowcoreBlog.ServiceDefaults`,
   `snowcoreBlog.ApplicationLaunch*`) TOGETHER.
2. `pwsh -File snowcoreBlog.Backend/pack-shared-packages.ps1`
3. Clear the local cache: delete `snowcoreblog.*` folders under
   `E:\Cache\Nuget\packages`, then restore/rebuild the affected backend
   services.

Key invariant: backend microservices resolve the NEW nupkg — restore must not
serve a stale `snowcoreBlog.PublicApi` from the feed or user cache.

## Self-Verification Checklist

**Edit & verify (Steps 1–2)**
- [ ] Every Universal edit exists only in `snowcoreBlog.Backend/snowcoreBlog.Universal/`.
- [ ] Frontend and Console Universal checkouts untouched by hand.
- [ ] `snowcoreBlog.Universal.sln` (or the touched csproj) builds clean.

**Propagate (Steps 3–4)**
- [ ] Committed on `release` and pushed; Backend Universal `HEAD == origin/release`.
- [ ] Frontend + Console Universals fast-forwarded to that SHA and clean.
- [ ] Frontend.sln and Console.sln build against the pulled copies.

**Pin & pack (Steps 5–6)**
- [ ] `git add snowcoreBlog.Universal` committed in Backend, Frontend, Console; no `+` on `submodule status`.
- [ ] Root repo has the three consumer pointer bumps staged/committed.
- [ ] If a packed project changed: pack-script version + `Directory.Packages.props` bumped together, pack re-run, `snowcoreblog.*` cache cleared, consumers restored.

## Red Flags

- **Hand-copying into all three checkouts** — the same generated class lands as
  three separate working-tree changes: the session "changes" list fills with
  duplicates, and the next pull in each consumer checkout conflicts with the
  hand-made edits. Builds may still pass, so the damage is invisible until sync.
- **Committing or pushing from a Frontend/Console Universal checkout** —
  creates a split-brain: two checkouts ahead of origin with different commits,
  and later pulls produce real merge conflicts instead of fast-forwards.
  All Universal commits originate from the Backend checkout.
- **Pulling into a dirty consumer Universal without resolving it first** —
  the pull aborts on local changes, or worse, merges hand-copied duplicates as
  if they were independent work. Verify-then-discard (Step 4) is mandatory.
- **Skipping the pointer bumps (Step 5/6)** — every `git submodule status`
  shows `+`, and any fresh `git submodule update --init` (CI, new clone,
  colleague) silently reverts to the old Universal; the change looks done
  locally but breaks everywhere else.
- **Skipping the repack cycle for packed projects** — backend microservices
  consume `snowcoreBlog.PublicApi`/`ServiceDefaults`/`ApplicationLaunch` as
  NuGet packages, so without the version bump + pack + cache clear they keep
  restoring the stale nupkg: compiles fail with missing DTO members even though
  the submodule is current.
- **Wrong branch in the submodule** — Universal has no `main`; commits go to
  `release`. After `git submodule update` HEAD is often detached — committing
  on detached HEAD orphanes the commit. Always `switch release` first.

## References

- `.ai/rules/git-flow.md` — the propagation rules this skill implements
  (mirroring, pointer bumps, local feed repack).
- `AGENTS.md` ("Multi-repo architecture") — submodule table and the
  local-nuget-feed consumption model.
- `snowcoreBlog.Backend/pack-shared-packages.ps1` — the packed-project list
  and `$Version` parameter to bump.
- Root `Directory.Packages.props` — the `snowcoreBlog.*` `PackageVersion`
  entries that must move together with the pack script.
- `snowcoreBlog.Universal/snowcoreBlog.Universal.sln` — what Step 2 compiles
  (PublicApi, ServiceDefaults, all UniversalModules).
- `frontend-api-clients` skill — downstream RefIt/Apizr wiring once contracts
  have landed in the Frontend's pulled copy.
