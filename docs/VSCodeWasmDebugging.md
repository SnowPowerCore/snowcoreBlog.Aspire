# VS Code Debugging Setup — WASM & Aspire

Why `.vscode/launch.json`, `tasks.json` and `settings.json` are shaped the way
they are. Distilled from debugging sessions on this machine; verified facts,
not guesses.

## WASM debugging (snowcoreBlog.Frontend.WasmForDebugging)

The project serves a standalone WASM app for frontend debugging without the
full Aspire stack (see AGENTS.md "Build").

Hard constraints (verified from the C# extension internals):

- **`csharp.wasm.debug.useVSDbg: true` is required for C# breakpoints**
  (set in `.vscode/settings.json`). Without it the extension uses the legacy
  `/_framework/debug/ws-proxy` path, which 302-redirects the WebSocket
  handshake — Node/ws clients do not follow WS redirects, so the .NET debug
  tunnel never establishes and breakpoints stay gray
  ("Breakpoint has not been processed by the debugger").
- **.NET WASM breakpoints require a real Chromium with a remote-debugging TCP
  port.** The integrated browser tab only exposes an in-process CDP session
  (no TCP listener on the VS Code process); it works for JS debugging and
  console capture, but C# breakpoints are ALWAYS gray there. This is a
  transport limitation — no timeout helps.
- **Edge hang root cause**: when js-debug launches Edge WITHOUT a dedicated
  `userDataDir`, the new window joins the running everyday-Edge process and
  `--remote-debugging-port` is silently DROPPED → the debug bridge waits
  forever → timeout. Fix: add `browserConfig.userDataDir`
  (e.g. `${workspaceFolder}/.vscode/edge-debug-profile`) to the browser
  config of the launch entry.
- **Never run `dotnet watch` under a `coreclr` debug session** — the dev
  server's proxy/websocket teardown throws unhandled
  `ConnectionResetException` under the debugger and kills the session.
  Keep watch as a background task (`tasks.json`, `isBackground` with
  endsPattern `Now listening on:`) and use a `blazorwasm` `request: attach`
  config with it as `preLaunchTask`.
- **The debug-dropdown selection is sticky BY NAME** — programmatic starts
  (workbench `debug.start`) use the stored selection; reordering
  `launch.json` does not override it. Pick the intended config explicitly
  once after adding/reordering entries.

## Aspire dashboard

`launchSettings.json` pins `ASPNETCORE_URLS=https://localhost:17188` for the
AppHost dashboard. The AppHost prints the login URL
(`https://localhost:17188/login?t=<token>`, a FRESH token each run —
`DASHBOARD__FRONTEND__BROWSERTOKEN` is ignored). The
"C#: snowcoreBlog.Aspire [https]" launch config uses `serverReadyAction` with
`openIntegratedBrowser` and a pattern matching that URL to auto-open and
auto-login the dashboard in the integrated browser.

## Machine-specific facts

- NuGet package cache: `E:\Cache\Nuget\packages\<id>\<version>\` (NOT under
  the user profile).
- Edge is installed, Chrome is not.
