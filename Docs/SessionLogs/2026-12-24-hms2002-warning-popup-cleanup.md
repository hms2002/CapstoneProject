# Warning popup cleanup

- SceneTransitionCoordinator dismisses the outgoing warning after accepting travel, before both fade and no-fade paths. Rejected travel keeps its feedback.
- WarningPopupPlayback -> UIManager -> WarningPopupService -> WarningPopupUI forwards dismissal without a direct Infrastructure dependency on UI. The view cancels its timer on replacement, dismissal or disable and ignores requests while inactive.
- UI and Infrastructure MSBuild passed. Runtime git diff --check passed. Assembly-CSharp failed with CS2001 for missing Assets/Scripts/{Teleport,MainMenu,Moving}.cs.
- Unity play not run. Check rapid travel after a blocked portal, replacement warnings and disable/re-enable. The original interruption was not reproduced locally.
