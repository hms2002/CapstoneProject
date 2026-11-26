# Demon King HeavySlash wall-safe commit

- Created: 2026-11-06. Author: `nadoman354`, confirmed with `gh api user --jq .login`.
- Mode: Implementation. Scope: the user's approved HeavySlash fix following source investigation; no matching ActiveTask. Other patterns are excluded.
- Goal: apply body-sized wall clearance after player-based position correction, and keep warning geometry aligned with actual slash damage and presentation.

## Changes and reasons

- [DemonKingAbilityLogics.cs](../../Assets/_Project/Runtime/Features/Bosses/DemonKing/Abilities/DemonKingAbilityLogics.cs): changes are confined to `AbilityLogic_DemonKingHeavySlash`. Prediction clamps the proposed commit root with the existing body-probe/Rigidbody wall cast, then derives the warning origin from `SwordSlashOrigin` at that safe root. The direction is recomputed toward the player from this corrected origin. Final lock-on, slash VFX, sector damage and follow-up explosion lanes share the locked geometry.
- Commit dash rechecks wall clearance, waits for its own motor motion to finish consuming physics steps, cancels remaining motion in `finally`, and no longer overwrites the motor's result with an unchecked endpoint. The existing no-motion and zero-duration position-write paths use a checked move that also synchronizes the Rigidbody/Transform. The first-approach no-motion branch uses the same checked move.
- If the achieved root is more than 0.05 world units from the locked commit root, the slash and follow-ups are skipped. This covers a newly obstructed or interrupted arrival without moving the attack outside the warning. Tiny arrival differences retain the exact locked damage/VFX geometry.
- [BossAndMobEncounterStructure.md](../StructureMemory/ScriptSystems/BossAndMobEncounterStructure.md): replaced the obsolete first-approach-only description with the current prediction, lock-on and arrival flow.
- [ErrorLog.md](../ErrorLog.md): appended the commit-stage fix and validation limits to the existing 2026-09-18 HeavySlash wall-bypass entry.
- This SessionLog records scope, verification and remaining manual acceptance. Existing scene/font/settings changes in the working tree were left untouched.

## Verification

- Source/reference/diff review: player anchoring is followed by the body cast; zero movement is allowed at a wall; corrected socket origin is computed before warning creation/update; lock-on and all slash hit/VFX consumers retain the same origin, direction, radius and angle. Failed arrival exits before spawning slash VFX or explosion lanes.
- Motion completion/cancellation and afterimage cleanup were inspected. No public API, namespace, asmdef, serialized field/schema, scene, prefab, GUID, Animator, damage amount or authored duration/range changed. The existing private cast helper name remains compatible with its existing reflection-based regression caller; that regression was not run.
- `Gameplay.csproj` already includes the edited source. Visual Studio 18 MSBuild `Gameplay.csproj /t:Build /p:Configuration=Debug /p:BuildProjectReferences=false` completed with exit 0. Build output: `Library/CodexDemonKingHeavySlash20261106/console.log`. API deprecation/unused-field warnings were emitted elsewhere; no diagnostic named the edited source. Dependencies used existing build outputs.
- Scoped `git diff --check` passed. Changed Markdown links and folder paths were checked. The whole-tree whitespace check also reported pre-existing trailing whitespace in the user's unrelated `ProtoTypeHub.unity` diff; it was not modified.
- Automated tests, Unity Editor import/compilation, Play Mode and a Player build were not executed. MSBuild success is compile evidence, not confirmation that the reported runtime symptom is resolved.

## Remaining manual acceptance

1. Use HeavySlash in open ground: tracking and final blink remain readable; slash VFX and damage use the warned sector; follow-up explosion lanes originate from the same point.
2. Stand near each arena wall and a corner, including moving across the boss during tracking: the final destination stays body-clear, and warning/attack geometry follows the safe destination instead of preserving an impossible player anchor ratio.
3. At wall contact, verify zero-distance commits can still attack without moving into the wall. Check low and high frame rates for normal arrival and end-pose timing.
4. Change an obstruction after lock-on or interrupt the dash: no endpoint teleport, no displaced slash/follow-ups on failed arrival, and no remaining motion/afterimage.

Suggested Later: WallBounceRush and other patterns' direct position writes remain outside this slice. The earlier investigation has not established their runtime failure cases.

## Doc Impact Check

- Categories: SessionLog, StructureMemory, ErrorLog (updated existing entries).
- DecisionLog: not updated; this is a local correction to the existing warning/movement contract.
- No Architecture/Contracts promotion or Presentation HTML stale candidate was identified. Presentation files were not modified.
