# GAS attribute change batches

- Replaced HP repair snapshots and static restore guards with per-owner AttributeSet batches, linked health normalization and reason-aware notifications. Updated reward, upgrade, restore, GE damage, heal/cost, popup, relic and rush paths. See WeaponAndGASStructure and SceneRuntimeSaveStructure.
- Unity PlayMode: 85/85 passed in LevelRewardStatRuntime, ElementHitDamage, ElectricRelic, FixedAttackRelic, PotionReward and LevelRewardReroll suites (Logs/GasChangeBatch.xml). First pass exposed stale RedContract/RotatingIornBall test expectations; verified descriptions and logic swap in 00bcd4ade before correcting those test cases only.
- No manual playtest, full scene/standalone validation or performance profiling. Legacy unspecified changes retain decrease-based behavior; next-frame restore confirmation remains separate.
