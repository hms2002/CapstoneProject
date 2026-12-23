# Boss shortcut landing

- DungeonRoomBuilder.ReturnPortals orders reachable boss-room floor centers by distance from the original destination once per layout. ValidateBossLanding checks the center tile, footprint and live collisions.
- DungeonReturnTravel checks the ordered candidates for interaction and again after fade-out. Only a committed warp moves the landing target. Ordinary returns retain single-point validation.
- ProceduralPlayModeTests.csproj including Gameplay compiled with 280 warnings and zero errors; git diff --check passed. Unity play tests not run. Manually check a blocked center, obstruction during fade, all cells blocked and a cleared center on the next trip.
