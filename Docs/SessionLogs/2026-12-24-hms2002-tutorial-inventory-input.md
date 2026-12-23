# Tutorial inventory input

- PrototypeChestNavigation forwards left clicks on the highlighted HUD button through the inventory handler while the shield is active. AwaitOpen checks the actual open state for both HUD and bound shortcut requests.
- UI.csproj compiled with 94 warnings and no errors. git diff --check passed. Unity play tests not run; verify HUD click, rebound shortcut, outside click and transition after closing.
