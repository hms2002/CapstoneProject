---
status: proposed
authority: refactor-backlog
category: lifecycle-ownership
last_reviewed: 2026-11-08
---

# Dialogue Disable Session Cleanup

## Current problem and why it exists

`DialogueController.OnDisable` notifies the dialogue-ended callback, but does not end `sessionState.IsPlaying` or unregister from DialogueService. Unregistration happens on destruction. If only the controller is disabled during playback while the service stays active, `DialogueService.IsPlaying` continues reading the bound controller's session state; its Update can retain input/UI suppression and the external run-timer pause.

The existing normal EndDialogue path coordinates animated closing, portraits, callbacks and session teardown. Calling that asynchronous path from OnDisable is not a proven immediate abort. This finding is supported by source flow, not an executed Play Mode reproduction.

## Target shape

Reuse a single immediate, idempotent abort inside the existing controller/service owners. It should stop opening/closing callbacks, clear the session, notify cancellation once, release service-owned input/UI/timer state and establish explicit re-enable registration behavior. Keep the normal completed-dialogue animation and NPC reward/callback semantics.

## Risks

- Closing animations may not run after their owner is disabled; a simple call to normal EndDialogue can still leave work pending.
- An old tween/camera callback can finish after a new session begins unless ownership is checked.
- Unregister-only cleanup leaves stale controller state on re-enable. Reset-only cleanup can change callback/reward ordering.
- The separate portrait/emote OnDisable cleanup does not close this session ownership gap.

## Refactor trigger

A focused slice defining disable/destroy cancellation, re-enable behavior and callback ordering across controller, view, service and camera flows. Review authored references without scene migration. Manual acceptance should cover disable during opening, line playback and closing, then reopening; automated tests still require an explicit request under project rules.

## Related documents

- [Dialogue structure](../StructureMemory/ScriptSystems/DialogueNpcAffectionStructure.md)
- [Session log](../SessionLogs/2026-11-08-nadoman354-save-travel-failure-protection.md)
- [Controller](../../Assets/_Project/Runtime/UI/Dialogue/DialogueController.cs)
- [Service](../../Assets/_Project/Runtime/UI/Dialogue/DialogueService.cs)

## Status

proposed — source-confirmed lifecycle gap; immediate-abort behavior remains to be designed and verified.
