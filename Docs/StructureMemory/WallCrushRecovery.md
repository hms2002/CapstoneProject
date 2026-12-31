# Wall crush recovery

- DemonKingHomingMagic screens cardinal paths and destinations using the solid boss probe. Only this move supplies the optional per-step veto to AbilityMotionController2D.StartLunge. Cancellation clears the veto; projectile timing is independent.
- Core MovementMotor2D runs normal wall correction first. Only bodies with IWallReturnSource2D can recover from sustained residual solid overlap (depth > 0.01, drift <= 0.05, 0.30 seconds). Pauses, warps and disabled motors reset tracking.
- Gameplay SafetyTracker records eight actual safe positions separately from pit respawn tile centers. It rechecks nearby history, then concentric rings, rejecting changed room membership, unsafe terrain, solid enemies and wall crossings. Without a safe candidate there is no warp.
- Successful recovery stops motion and clears history. Refreshing tilemaps or warping also clears history. No new serialized setup is required on PF Player.
