---
name: fusion-realtime-author
description: >-
  How-to for ActualLab.Fusion realtime compute services in snowcoreBlog —
  IComputeService contracts with [ComputeMethod], Invalidation.Begin in Notify
  methods, backend AddFusionConfiguration, per-module frontend AddFusionClient
  (websocket peer + registration ORDER), and ComputedStateComponent UI
  consumers. Use when adding or changing realtime values like nickname
  availability.
scope: project
---

# Fusion Realtime Author

Use this skill when a value must update live across clients (availability
checks, live counters) or when touching the Fusion wiring.

## When to Invoke

- "nickname should update without refresh", "realtime availability"
- Adding a compute service, a claim-provider style invalidation, or a UI
  component that re-renders on compute changes

## When NOT to Invoke

- One-shot request/response (plain Apizr call)
- SSE step progress of a running flow (see `sse-step-progress`)

## Background

Fusion contracts live in the ×3-mirrored PublicApi
(`PublicApi/Services/INickNameAvailabilityService.cs`); implementations in the
owning service (`ReadersManagement/Services/NickNameAvailabilityService.cs`).
Frontends become replicas over a websocket per gateway route (`/fusion/ws`).
ActualLab.Fusion is 16.2 (packages in root `Directory.Packages.props`).

## Step 1 — Contract (PublicApi, mirrored ×3)

```csharp
using ActualLab.Fusion;

public interface INickNameAvailabilityService : IComputeService
{
    [ComputeMethod]
    Task<NickNameAvailability> GetAsync(string nickName, CancellationToken cancellationToken = default);

    Task NotifyReservedAsync(string nickName, CancellationToken cancellationToken = default);
}
```

The DTO returned by compute methods must be MessagePack-serializable — since
v16.2 Fusion RPC's default wire format is MessagePack (`RpcByteMessageSerializerV5`
over `MessagePackByteSerializer`), NOT MemoryPack (MemoryPack support is being
retired upstream):

```csharp
using System.Runtime.Serialization;
using MessagePack;

[DataContract, MessagePackObject]
public sealed partial record NickNameAvailability(
    [property: DataMember(Order = 0), Key(0)] NickNameAvailabilityStatus Status,
    [property: DataMember(Order = 1), Key(1)] DateTimeOffset? CheckedAt = null);
```

Keep `[DataMember(Order = n)]` equal to `[Key(n)]` (System.Text.Json also
touches these DTOs via the service serialization context). A DTO without
`[MessagePackObject]`/`[Key(n)]` throws
`InvalidOperationException: Type '...' is not found in
DefaultMessagePackFormatterFactory` when the first RPC response is serialized.
Every PublicApi mirror needs the fix in the same changeset — propagate via
`universal-submodule-sync`. Restart BOTH backend and frontend after touching
these.

## Step 2 — Backend implementation + invalidation

```csharp
public class NickNameAvailabilityService(...) : INickNameAvailabilityService
{
    [ComputeMethod]
    public virtual async Task<NickNameAvailability> GetAsync(string nickName, CancellationToken cancellationToken = default)
    { ... }

    public Task NotifyReservedAsync(string nickName, CancellationToken cancellationToken = default)
    {
        using (Invalidation.Begin())
        {
            _ = GetAsync(candidate, cancellationToken);   // registers the invalidation key; does NOT run
        }
        return Task.CompletedTask;
    }
}
```

`[ComputeMethod]` methods must be `virtual`; invalidation is declarative —
calling `GetAsync` inside `Invalidation.Begin()` only registers the key.
Register the service with `builder.Services.AddFusionConfiguration()`
(ReadersManagement `Extensions/Startup/FusionConfigurationExtensions.cs`). The
shared wiring lives in the backend Realtime module
(`snowcoreBlog.Backend/Shared/Realtime/FusionRealtimeConfigurationExtensions.cs`,
package `snowcoreBlog.Backend.Realtime`): `AddFusionRealtime(addComputeServices)`
/ `UseFusionRealtime` register the Fusion host, WebSocket server, Blazor
authentication and presence reporter; each service's
`FusionConfigurationExtensions` is a thin wrapper that only supplies its
compute services via `fusion.AddServer<TService, TImpl>()`.

## Step 3 — Frontend client (per module, ORDER matters)

`Modules/<Area>/Extensions/FusionConfigurationExtensions.cs` → `AddFusionClient`:

```csharp
var fusion = services.AddFusion();
fusion.AddBlazor();                                    // registers scoped CircuitHub — required by ComputedStateComponent
fusion.AddClient<INickNameAvailabilityService>();
fusion.Rpc.AddWebSocketClient($"{gatewayUrl}{FusionWebSocketSuffix}");   // wss://localhost/api/readers + /fusion/ws
services.AddScoped<IUpdateDelayer>(c => new UpdateDelayer(c.UIActionTracker(), 0.25));
```

**Registration order is load-bearing**: `AddReadersManagement` must run BEFORE
`AddAuthorsManagement` in `ClientShared/Extensions/ServiceCollectionExtensions.cs`
— the authors module `Replace()`es the shared Fusion singletons
(`RpcWebSocketClientOptions` and `RpcOutboundCallOptions`); reversed order
breaks the authors RPC peer ("Endpoint not found"). A THIRD Fusion module must
respect the same chain and re-check what it replaces.

## Step 4 — UI consumer

```razor
@inherits ComputedStateComponent<NickNameAvailability>
@inject INickNameAvailabilityService GetNickNameAvailability
```

`ComputedStateComponent<T>` (ActualLab.Fusion.Blazor) re-renders when the
compute invalidates — this is why `fusion.AddBlazor()` is mandatory. See
`Modules/ReadersManagement/Components/NickName/NickNameAvailabilityIndicator.razor`.
Note the repo-wide ConfigureAwait.Fody weaving: any manual `StateHasChanged`
after `await` needs `await InvokeAsync(StateHasChanged)`.

Debounced inputs follow the nickname-indicator pattern:

- There is NO mid-compute state push — `ComputedState<T>.Value` is get-only.
  A pending indicator ("Checking...") is DERIVED at render time
  (`Candidate != _computedCandidate`), never stored.
- Debounce (400 ms, CTS last-writer-wins) in `OnParametersSetAsync`, then
  `State.Recompute()`. Set options to `UseAllRenderPoints` ONLY — the default
  `RecomputeStateOnParameterChange` would recompute per keystroke and defeat
  the debounce.
- Render guards: `Snapshot.IsInitial` → idle; `State.HasError` + new candidate
  → idle (fail soft); `State.HasError` + matching candidate →
  `LastNonErrorValue` (`State.Value` THROWS on an errored computed).

## Red Flags

- A second module calling `AddWebSocketClient` without checking what the
  previous module replaced.
- `[ComputeMethod]` without `virtual`, or invalidation that CALLS the method
  outside `Invalidation.Begin()` (that EXECUTES it).
- Fusion contract added to one PublicApi mirror only.
- Compute-result DTO without `[MessagePackObject]` + `[Key(n)]` (Fusion 16.2
  RPC is MessagePack; first RPC response throws
  `InvalidOperationException ... not found in DefaultMessagePackFormatterFactory`).
- `AddBlazor()` forgotten on a frontend that uses `ComputedStateComponent`
  (CircuitHub resolution failure).
- Hardcoding the websocket URL instead of the module's gateway-url constant.

## Reference implementations

- Contract + impl + invalidation: `snowcoreBlog.Frontend/snowcoreBlog.Universal/PublicApi/Services/INickNameAvailabilityService.cs`, `snowcoreBlog.Backend/BusinessServices/ReadersManagement/Services/NickNameAvailabilityService.cs`
- Client wiring: `snowcoreBlog.Frontend/Modules/ReadersManagement/Extensions/FusionConfigurationExtensions.cs` (and the AuthorsManagement twin)
- Order coupling: `snowcoreBlog.Frontend/snowcoreBlog.Frontend.ClientShared/Extensions/ServiceCollectionExtensions.cs`
- UI: `snowcoreBlog.Frontend/Modules/ReadersManagement/Components/NickName/NickNameAvailabilityIndicator.razor`
