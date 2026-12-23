# Level reward key guide

- GlobalUIRoot.prefab: LevelUpPrompt uses InputActionGlyphPresenter for the primary LevelRewardOpen binding. A separate fallback label preserves the localized reward caption when no icon exists.
- Checked action ID, script GUID, image and label references, Q/R mappings and git diff --check. No runtime code or input changes. Unity play not run; check rebinding while the prompt is visible.

- Follow-up: InputActionGlyphPresenter supports an opt-in width multiplier for sprites at least 1.5 times as wide as tall. Only GlobalUIRoot/LevelUpPrompt uses 1.3 (60 to 78); standard keys restore the authored width. UI build: 84 warnings, zero errors. Diff check passed; visual review in Unity pending.

- WeaponSwapHintPresenter now uses the same 1.3 multiplier in GlobalUIRoot. InputGlyphVisualUtility shares the sizing rule with InputActionGlyphPresenter. UI build: 171 warnings, zero errors; diff check passed. Unity visual review pending.

- Final sizing rule: both presenters pass the bound key to InputGlyphVisualUtility. Only LeftShift, RightShift and Space use 1.3 with the existing aspect preservation. Ctrl and all other keys use the original width. UI build: 171 warnings, zero errors. Diff check passed; Unity play not run.

- PrototypeChestNavigation uses InputGlyphVisualUtility.ResolveKeycapWidth for inventory instruction layout, including the 8-unit gap and screen fit. The tutorial image preserves aspect; potion guidance is unchanged. UI build: 171 warnings, zero errors. Diff check passed; Unity play not run.
