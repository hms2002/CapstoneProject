# Refresh wording, minimap cycling and chest counts

- GameText tables (all five locales), RunLevelRewardOffers, FullLocalizationValidation, the chest upgrade node/effect and GlobalUIRoot use the shop refresh wording. Existing localization keys and format arguments remain intact.
- DungeonMinimapSizeController cycles collapsed, normal, expanded, collapsed. InputBindingDefaultsSO, InputBindingDefaults and InputBindingService retain the old expansion binding for saved profiles. ID 19 remains reserved but is not remappable. TitleScene and GlobalUIRoot each have 18 authored rows.
- Follow-up: DungeonMinimapView uses one button outside MapBody showing the current linear scale or OFF. Clicks and the existing M binding share the same cycle. UI.csproj built with 350 warnings and no errors; removed references and whitespace checked. Confirm click-to-reopen in Unity.
- Four kill-lock chest prefabs sort only Canvas_RemainText on UI at -100, above foreground props and below standard UI.
- Editor.csproj built with 433 warnings and no errors. Checked serialized row counts, deleted references, display strings and diff whitespace. No automated Unity tests. Check in play: remapping and cycling, localized button fit, pillar occlusion and menu overlap.
