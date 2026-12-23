# Portal and lake merge fixes

DungeonReturnPortal exposes the existing Configure flag to DungeonReturnTravel. DungeonBossShortcutInstaller and DungeonBossShortcut.prefab no longer write the obsolete serialized flag. DungeonReturnPortalPlayModeTests uses the production flag and localization key. Translation tables unchanged.

GlobalUIRoot_Water.prefab inherits UpgradeTreePanel's lake component instead of overriding it with a missing ID. UpgradeLakeMaterialSynchronizationPlayModeTests verifies the actual reference and single component.

Unity reimport without broken PPtr. Logs/PortalLakeMerge.xml: 172/172 selected PlayMode tests passed. Editor and ProceduralPlayModeTests MSBuild: zero errors. No standalone build. Test-generated backup and prewarm trace changes left separate from this fix.
