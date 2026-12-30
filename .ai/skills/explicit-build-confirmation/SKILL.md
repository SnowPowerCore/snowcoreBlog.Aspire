---
name: explicit-build-confirmation
description: >-
  Procedural workflow for the mandatory developer dialog before running
  `dotnet build` during feature finalization. Use when: finalizing a feature,
  feature wrap-up, validation build after code is complete, "before you build,
  ask me", skipping the build. Covers the ask_user dialog gate, skip
  handling, and the mode-independence requirement (works under Assisted
  Permissions, Allow all, and autopilot).
scope: project
---

# explicit-build-confirmation

Before the first `dotnet build` of the feature-finalization phase, ask the
developer via the `ask_user` tool. Never rely on the permission system to
produce that prompt.

## When to Invoke

- The feature's code changes are complete and you are about to run
  `dotnet build` as a validation step (solution-wide or per-project,
  including throwaway `-o .\artifacts\verify-*` verify builds).
- The user says "finalize", "wrap up", "let's finish the feature", or
  "validate" and a build is part of the finishing steps.
- The user asks you to skip a build or complains you build too eagerly.

## When NOT to Invoke

- Intermediate compile checks during active development (fix-build-fix
  loops while writing code) — build freely, no dialog.
- `dotnet test`, `dotnet format`, `aspire run` — this skill gates builds
  only; leave their behavior unchanged.
- The user explicitly asked for a build in their current message ("build
  it now", "run the build") — the request itself is the consent.
- Non-dotnet builds (npm, MAUI device targets invoked by other tooling).

## Background: why ask_user, not permissions

Permission prompts are a mode-dependent mechanism. Under "Assisted
Permissions" gated calls prompt the user; under "Allow all" or autopilot the
same calls run silently. A skill cannot raise a permission prompt, so the
only mechanism that shows a dialog in every mode is an explicit `ask_user`
tool call made by the agent. This skill turns that call into a hard gate for
the finalization build, independent of the active permission mode.

The gate applies once per finalization phase: the first build asks, consent
carries to all subsequent builds of that same finalization. A new
finalization phase (new feature, or resumed after unrelated work) asks
again.

## Procedure

1. Finish all code changes for the feature first. Do not ask before writing
   code.
2. On reaching the point where the finalization plan calls for `dotnet
   build`, call `ask_user` with one boolean field:

   - Message: "Feature is complete. Run `dotnet build` now, or skip the
     build and finish without it?"
   - Field: `run_build`, boolean, title "Run `dotnet build`", default
     `true`.

3. If the user confirms: run the build, report the result, continue with
   any remaining finishing steps (tests, format, docs, summary).
4. If the user declines or cancels: do not run the build. Do not substitute
   a different build invocation. Continue with the remaining finishing
   steps that do not require a build, and report which steps were skipped.
5. Ask again later only if the user asks you to build, or a genuinely new
   finalization phase starts.

## Self-Verification Checklist

- [ ] The dialog used `ask_user`, not a plain-text question and not a
      permission-gated call.
- [ ] No `dotnet build` ran before the dialog in this finalization phase.
- [ ] A "no" answer resulted in zero build invocations for that phase.
- [ ] Remaining non-build finishing steps still ran after a "no".
- [ ] Intermediate builds during the coding phase did not trigger the
      dialog.

## Common Mistakes

1. **Relying on the permission prompt** — under "Allow all" or autopilot the
   permission system approves the build silently; the developer sees no
   dialog at all. Only an explicit `ask_user` call is mode-independent.
2. **Asking in plain text instead of `ask_user`** — a question buried in the
   response text is easy to miss or answer after the build already ran; the
   structured dialog blocks execution until answered.
3. **Building first, asking after** — running `dotnet build` and then
   mentioning it defeats the purpose; the developer cannot retroactively
   un-run it.
4. **Treating "skip build" as "skip finalization"** — a declined build is a
   declined build, not a signal to stop. Tests, lint, docs and the final
   summary still proceed.
5. **Re-asking for every build** — consent covers the whole finalization
   phase; asking before the second and third build is noise the developer
   did not want.
6. **Gating test or format commands** — this gate is build-only. Wrapping
   `dotnet test` or `dotnet format` in the same dialog silently expands the
   developer's burden beyond what they asked to confirm.

## References

- Permission-mode behavior and the sandbox guidance in the system prompt —
  source of the "permissions do not guarantee a prompt" invariant.
- [`caveman`](../caveman/SKILL.md) — template for a scoped behavior skill
  with procedure, mistakes, and persistence rules instead of code
  touch-points.
- AGENTS.md "Build" section — defines `dotnet build <proj> -o
  .\artifacts\verify-*` as the standard verify-build variant covered by
  this gate.
