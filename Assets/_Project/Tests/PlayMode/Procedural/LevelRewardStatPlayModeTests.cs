#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityGAS;
using Object = UnityEngine.Object;

public sealed class LevelRewardStatOfferPlayModeTests
{
    private const string Root = "Assets/_Project/Data/Progression/Leveling/";
    private List<LevelRewardDefinitionSO> rewards;

    [SetUp]
    public void SetUp() => rewards = AssetDatabase.LoadAssetAtPath<LevelRewardCatalogSO>(Root + "Rewards/Catalog/LevelRewardCatalog.asset")
        .Rewards.OrderBy(value => value.RewardId, StringComparer.Ordinal).ToList();

    [Test]
    public void AuthoredCatalog_PreservesSeventeenOneShotsAndAddsTwelveThreeTierStatFamilies()
    {
        Assert.That(rewards.Count, Is.EqualTo(53));
        Assert.That(rewards.Select(value => value.RewardId).Distinct().Count(), Is.EqualTo(53));
        var stats = rewards.Where(value => StatIncreaseLevelRewardEffectSO.Find(value) != null).ToList();
        Assert.That(stats.Count, Is.EqualTo(36));
        Assert.That(stats.All(value => value.AllowMultipleSelections), Is.True);
        Assert.That(rewards.Except(stats).All(value => !value.AllowMultipleSelections), Is.True);
        var families = stats.GroupBy(LevelRewardOfferRoller.Kind).ToList();
        Assert.That(families.Count, Is.EqualTo(12));
        foreach (var family in families)
        {
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, family.Select(value => StatIncreaseLevelRewardEffectSO.Find(value).Tier));
            Assert.That(family.All(value => value.Icon != null && value.Icon.rect.size == new Vector2(80, 128)), Is.True);
            Assert.That(family.All(value => AssetDatabase.GetAssetPath(value.Icon).EndsWith("/Stat_Card.png")), Is.True);
        }
        Assert.That(families.Any(family => StatIncreaseLevelRewardEffectSO.Find(family.First()).Stat == StatId.MaxHealth), Is.False);
    }

    [Test]
    public void SixThousandOffers_HaveDistinctKindsAndExpectedCompositionTiersAndElementGroupWeight()
    {
        var output = new List<string>();
        var previous = new HashSet<string>();
        var byId = rewards.ToDictionary(value => value.RewardId);
        int twoStat = 0, singleStat = 0, singleElement = 0, statTotal = 0;
        var tiers = new int[3];
        var random = new System.Random(102930);
        for (int i = 0; i < 6000; i++)
        {
            Assert.That(LevelRewardOfferRoller.Roll(rewards, previous, random, output), Is.True);
            Assert.That(output.Count, Is.EqualTo(3));
            Assert.That(output.Select(id => LevelRewardOfferRoller.Kind(byId[id])).Distinct().Count(), Is.EqualTo(3));
            var stats = output.Select(id => StatIncreaseLevelRewardEffectSO.Find(byId[id])).Where(value => value != null).ToList();
            Assert.That(stats.Count, Is.InRange(1, 2));
            if (stats.Count == 2) twoStat++;
            else { singleStat++; if (stats[0].IsElement) singleElement++; }
            foreach (var stat in stats) { tiers[stat.Tier]++; statTotal++; }
        }
        Assert.That(twoStat / 6000f, Is.InRange(.58f, .62f));
        Assert.That(tiers[0] / (float)statTotal, Is.InRange(.68f, .72f));
        Assert.That(tiers[1] / (float)statTotal, Is.InRange(.23f, .27f));
        Assert.That(tiers[2] / (float)statTotal, Is.InRange(.04f, .06f));
        Assert.That(singleElement / (float)singleStat, Is.InRange(.085f, .14f));
    }

    [Test]
    public void SeedAndOfferIdentity_FixKindsValuesAndOrder()
    {
        var first = new List<string>();
        var second = new List<string>();
        var previous = new HashSet<string>();
        LevelRewardOfferRoller.Roll(rewards, previous, new System.Random(9876), first);
        LevelRewardOfferRoller.Roll(rewards, previous, new System.Random(9876), second);
        CollectionAssert.AreEqual(first, second);
    }

    [TestCase("Attack", 3)]
    [TestCase("CritDamage", 3)]
    [TestCase("SkillDamage", 1)]
    public void AuthoredCardView_ProjectsNewArtworkValueAndSelectionId(string family, int tier)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/GlobalUIRoot.prefab");
        var viewType = Type.GetType("LevelRewardCardView, UI", true);
        var template = prefab.GetComponentsInChildren(viewType, true).First();
        var holder = new GameObject("Stat card presentation test");
        holder.SetActive(false);
        try
        {
            var instance = Object.Instantiate(template.gameObject, holder.transform);
            var view = instance.GetComponent(viewType);
            var definition = AssetDatabase.LoadAssetAtPath<LevelRewardDefinitionSO>(Root + "Rewards/Definitions/Reward_Stat_" + family + "_" + tier + ".asset");
            string selected = null;
            viewType.GetMethod("Bind").Invoke(view, new object[] { definition, 0, null, new Action<string>(id => selected = id) });
            var serialized = new SerializedObject(view);
            var image = (Component)serialized.FindProperty("iconImage").objectReferenceValue;
            Assert.That(image.gameObject, Is.EqualTo(instance));
            Assert.That(image.GetType().GetProperty("sprite").GetValue(image), Is.EqualTo(definition.Icon));
            var title = serialized.FindProperty("displayNameText").objectReferenceValue;
            Assert.That(title.GetType().GetProperty("text").GetValue(title), Is.EqualTo(definition.DisplayName));
            var description = serialized.FindProperty("descriptionText").objectReferenceValue;
            Assert.That(description.GetType().GetProperty("text").GetValue(description), Is.EqualTo(definition.Description));
            var button = viewType.GetProperty("SelectButton").GetValue(view);
            var click = button.GetType().GetProperty("onClick").GetValue(button);
            click.GetType().GetMethod("Invoke", Type.EmptyTypes).Invoke(click, null);
            Assert.That(selected, Is.EqualTo(definition.RewardId));
        }
        finally { Object.DestroyImmediate(holder); }
    }

    [Test]
    public void RerollsPreferNovelKinds_AndCannotUseAnotherAttackTierAsANewKind()
    {
        var attack = rewards.Single(value => value.RewardId == "level_reward.stat.attack.t1");
        var fire = rewards.Single(value => value.RewardId == "level_reward.stat.fire.t3");
        var special = rewards.First(value => StatIncreaseLevelRewardEffectSO.Find(value) == null);
        var previous = new HashSet<string>(new[] { attack, fire, special }.Select(LevelRewardOfferRoller.Kind));
        var byId = rewards.ToDictionary(value => value.RewardId);
        var result = new List<string>();
        for (int seed = 0; seed < 100; seed++)
        {
            LevelRewardOfferRoller.Roll(rewards, previous, new System.Random(seed), result);
            Assert.That(result.All(id => !previous.Contains(LevelRewardOfferRoller.Kind(byId[id]))), Is.True);
        }
        Assert.That(LevelRewardOfferRoller.Kind(attack), Is.EqualTo(LevelRewardOfferRoller.Kind(
            rewards.Single(value => value.RewardId == "level_reward.stat.attack.t3"))));
    }

    [TestCase(0, 3)]
    [TestCase(1, 3)]
    [TestCase(2, 3)]
    public void ExhaustedSpecials_BackfillWithDistinctStats(int specialCount, int expectedCards)
    {
        var eligible = rewards.Where(value => StatIncreaseLevelRewardEffectSO.Find(value) != null)
            .Concat(rewards.Where(value => StatIncreaseLevelRewardEffectSO.Find(value) == null).Take(specialCount)).ToList();
        var result = new List<string>();
        var byId = eligible.ToDictionary(value => value.RewardId);
        for (int seed = 0; seed < 40; seed++)
        {
            LevelRewardOfferRoller.Roll(eligible, new HashSet<string>(), new System.Random(seed), result);
            Assert.That(result.Count, Is.EqualTo(expectedCards));
            Assert.That(result.Select(id => LevelRewardOfferRoller.Kind(byId[id])).Distinct().Count(), Is.EqualTo(expectedCards));
            if (specialCount == 0) Assert.That(result.All(id => StatIncreaseLevelRewardEffectSO.Find(byId[id]) != null), Is.True);
        }
    }

    [TestCase(0, 1)]
    [TestCase(39, 1)]
    [TestCase(40, 2)]
    [TestCase(220, 5)]
    [TestCase(2540, 17)]
    [TestCase(3570, 20)]
    [TestCase(3810, 20)]
    public void TwentyLevelCurve_PreservesOverflowAndCalibratesTheOldBudget(int experience, int level)
    {
        var config = AssetDatabase.LoadAssetAtPath<LevelProgressionConfigSO>(Root + "LevelProgressionConfig.asset");
        Assert.That(config.MaxLevel, Is.EqualTo(20));
        var state = new LevelProgressionState();
        LevelProgressionCalculator.GrantExperience(state, experience, config.NextLevelRequirements);
        Assert.That(state.level, Is.EqualTo(level));
        Assert.That(state.pendingRewardCount, Is.EqualTo(level - 1));
        if (level == 20)
        {
            LevelProgressionCalculator.GrantExperience(state, 100000, config.NextLevelRequirements);
            Assert.That(state.pendingRewardCount, Is.EqualTo(19));
            Assert.That(state.currentExperience, Is.Zero);
        }
    }

    [TestCase("CritChance", .02f, .04f, .06f)]
    [TestCase("CritDamage", .04f, .08f, .12f)]
    [TestCase("AttackSpeed", .02f, .04f, .06f)]
    [TestCase("NormalDamage", .02f, .04f, .06f)]
    [TestCase("SkillDamage", .02f, .04f, .06f)]
    public void AuthoredCombatStatTiers_MatchTheApprovedBalance(string family, float first, float second, float third)
    {
        var values = Enumerable.Range(1, 3).Select(tier => AssetDatabase.LoadAssetAtPath<StatIncreaseLevelRewardEffectSO>(
            Root + "Rewards/Effects/Effect_Stat_" + family + "_" + tier + ".asset").Value).ToArray();
        CollectionAssert.AreEqual(new[] { first, second, third }, values);
    }
}

// 책임 : 레벨 보상의 누적, 플레이어 교체 및 씬 복원 시 능력치와 피격 상태를 검증한다.
public sealed class LevelRewardStatRuntimePlayModeTests
{
    private const string Rewards = "Assets/_Project/Data/Progression/Leveling/Rewards/";
    private const string Attributes = "Assets/_Project/Data/Attributes/Definitions/";
    private readonly List<Object> owned = new();
    private GameObject owner;
    private AttributeSet attributes;
    private AbilitySystem system;
    private PlayerCombatInput2D input;
    private PlayerInteractor2D player, originalPlayer;
    private GamePlayData data;
    private bool originalActive;
    private LevelProgressionState originalProgression;

    [SetUp]
    public void SetUp()
    {
        data = GamePlayDataManager.EnsureInstance().Data;
        originalActive = data.isRunActive;
        originalProgression = data.levelProgression;
        originalPlayer = PlayerRuntimeRegistry.CurrentPlayer;
        data.isRunActive = true;
        data.levelProgression = new LevelProgressionState { pendingRewardCount = 100 };
        CreatePlayer();
    }

    private void CreatePlayer(Scene scene = default)
    {
        owner = Own(new GameObject("Level reward stat owner"));
        owner.SetActive(false);
        if (scene.IsValid()) SceneManager.MoveGameObjectToScene(owner, scene);
        attributes = ConfigureAttributes(owner);
        Set(attributes, "maxLinks", new List<AttributeSet.MaxLink> { new()
        {
            value = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset"),
            max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset"),
            fillToMaxOnInitialize = true
        } });
        owner.AddComponent<TagSystem>();
        owner.AddComponent<GameplayEffectRunner>();
        system = owner.AddComponent<AbilitySystem>();
        Set(system, "damageProfile", Load<DamageProfileDefinition>("Assets/_Project/Data/Attributes/Formulas/DamageProfile.asset"));
        input = owner.AddComponent<PlayerCombatInput2D>();
        input.enabled = false;
        var sensor = new GameObject("InteractionSensor");
        sensor.transform.SetParent(owner.transform, false);
        sensor.AddComponent<BoxCollider2D>();
        sensor.AddComponent<PlayerInteractionSensor2D>();
        player = owner.AddComponent<PlayerInteractor2D>();
        player.enabled = false;
        owner.SetActive(true);
        RunLevelRewards.RegisterCatalog(Load<LevelRewardCatalogSO>(Rewards + "Catalog/LevelRewardCatalog.asset"));
        PlayerRuntimeRegistry.Register(player);
    }

    [TearDown]
    public void TearDown()
    {
        if (data != null) { data.isRunActive = false; RunLevelRewards.RebuildActiveEffects(); }
        if (player != null) PlayerRuntimeRegistry.Unregister(player);
        if (data != null) { data.isRunActive = originalActive; data.levelProgression = originalProgression; }
        if (originalPlayer != null) PlayerRuntimeRegistry.Register(originalPlayer);
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }

    [TestCase("Attack")]
    [TestCase("CritChance")]
    [TestCase("CritDamage")]
    [TestCase("Evasion")]
    [TestCase("AttackSpeed")]
    [TestCase("MoveSpeed")]
    [TestCase("NormalDamage")]
    [TestCase("SkillDamage")]
    [TestCase("Fire")]
    [TestCase("Electric")]
    [TestCase("Poison")]
    [TestCase("Bleed")]
    public void RepeatSelections_StackSurviveJsonAndPlayerRebuildAndRemoveOnlyOneSelection(string family)
    {
        var reward = Reward(family, 1);
        var effect = StatIncreaseLevelRewardEffectSO.Find(reward);
        var attribute = Field<AttributeDefinition>(effect, "attribute");
        var type = Field<ModifierType>(effect, "modifierType");
        float before = attributes.GetAttributeValue(attribute);
        for (int i = 0; i < 3; i++) Assert.That(RunLevelRewards.TrySelect(reward, out var error), Is.True, error);
        float Expected(int count) => type == ModifierType.Flat ? before + effect.Value * count : before * (1f + effect.Value * count);
        Assert.That(attributes.GetAttributeValue(attribute), Is.EqualTo(Expected(3)).Within(.0001f));

        string json = JsonUtility.ToJson(data.levelProgression);
        PlayerRuntimeRegistry.Unregister(player);
        Assert.That(attributes.GetAttributeValue(attribute), Is.EqualTo(before).Within(.0001f));
        data.levelProgression = JsonUtility.FromJson<LevelProgressionState>(json);
        PlayerRuntimeRegistry.Register(player);
        RunLevelRewards.RebuildActiveEffects();
        Assert.That(attributes.GetAttributeValue(attribute), Is.EqualTo(Expected(3)).Within(.0001f));
        Assert.That(RunLevelRewards.TryRemoveSelection(data.levelProgression.selectedRewards[1], out var failure), Is.True, failure);
        Assert.That(attributes.GetAttributeValue(attribute), Is.EqualTo(Expected(2)).Within(.0001f));
        data.levelProgression.Reset();
        RunLevelRewards.RebuildActiveEffects();
        Assert.That(attributes.GetAttributeValue(attribute), Is.EqualTo(before).Within(.0001f));
    }

    [Test]
    public void OfferReopenAndJsonRestore_PreserveCandidateIdsTiersAndRerollUsage()
    {
        data.levelProgression.rewardRandomSeed = 214358;
        Assert.That(RunLevelRewardOffers.TryEnsureOffer(5, out var error), Is.True, error);
        var ids = data.levelProgression.activeRewardOffer.candidateRewardIds.ToArray();
        Assert.That(RunLevelRewardOffers.TryEnsureOffer(5, out error), Is.True, error);
        CollectionAssert.AreEqual(ids, data.levelProgression.activeRewardOffer.candidateRewardIds);
        var previousKinds = RunLevelRewardOffers.CurrentCandidates.Select(LevelRewardOfferRoller.Kind).ToArray();
        Assert.That(RunLevelRewardOffers.TryReroll(out error), Is.True, error);
        Assert.That(RunLevelRewardOffers.CurrentCandidates.All(value => !previousKinds.Contains(LevelRewardOfferRoller.Kind(value))), Is.True);
        ids = data.levelProgression.activeRewardOffer.candidateRewardIds.ToArray();
        data.levelProgression = JsonUtility.FromJson<LevelProgressionState>(JsonUtility.ToJson(data.levelProgression));
        Assert.That(RunLevelRewardOffers.TryEnsureOffer(5, out error), Is.True, error);
        CollectionAssert.AreEqual(ids, data.levelProgression.activeRewardOffer.candidateRewardIds);
        Assert.That(RunLevelRewardOffers.RerollsUsed, Is.EqualTo(1));
    }

    [Test]
    public void CriticalAndEvasionOverflow_RemainsSelectableAndRawValuesExceedOne()
    {
        for (int i = 0; i < 20; i++) Assert.That(RunLevelRewards.TrySelect(Reward("CritChance", 3), out var error), Is.True, error);
        for (int i = 0; i < 40; i++) Assert.That(RunLevelRewards.TrySelect(Reward("Evasion", 3), out var error), Is.True, error);
        var provider = AbilityStatProviderFactory.Create(system);
        Assert.That(provider.Get(StatId.CritChanceFinal), Is.GreaterThan(1.2f));
        Assert.That(provider.Get(StatId.EvasionFinal), Is.EqualTo(.02f + 40 * .03f).Within(.0001f));
        Assert.That(Reward("CritChance", 3).CanSelect(new LevelRewardEligibilityContext(player, data.levelProgression), out _), Is.True);
        RunLevelRewards.RebuildActiveEffects();
        Assert.That(provider.Get(StatId.CritChanceFinal), Is.GreaterThan(1.2f));
        Assert.That(DamageFormulaUtil.PostProcess(provider, 10f, 0f, .999f).isCrit, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void NormalAndSkillCards_ChangeActualHpDamageAndFreezeAnExistingPayload(bool skill)
    {
        var ability = Own(ScriptableObject.CreateInstance<AbilityDefinition>());
        Field<HashSet<AbilityDefinition>>(input, skill ? "knownWeaponSkillAbilities" : "knownBasicAttackAbilities").Add(ability);
        var reward = Reward(skill ? "SkillDamage" : "NormalDamage", 3);
        Assert.That(RunLevelRewards.TrySelect(reward, out var error), Is.True, error);
        var fire = Load<GameplayTag>("Assets/_Project/Resources/Tags/Element.Fire.asset");
        var originalElements = new[] { new ElementDamageResult { elementType = fire, damage = 5f } };
        var snapshot = new CombatDamageSnapshot(10f, 2f, 3f, false, Array.Empty<ElementDamageResult>(), true, originalElements);
        var damage = Load<GameplayEffect>("Assets/_Project/Data/Abilities/Effects/GE_Damage_Spec.asset");
        var payload = CombatHitPayload.FromSnapshot(system, new AbilitySpec(ability), damage, null, snapshot, null, owner);
        Assert.That(payload.TotalHpDamage, Is.EqualTo(15.9f).Within(.0001f));
        Assert.That(originalElements[0].damage, Is.EqualTo(5f));
        Assert.That(payload.finalStaggerBuildUp, Is.EqualTo(2f));
        Assert.That(RunLevelRewards.TrySelect(reward, out error), Is.True, error);
        Assert.That(payload.TotalHpDamage, Is.EqualTo(15.9f).Within(.0001f));

        var target = Own(new GameObject("Stat reward damage target"));
        target.SetActive(false);
        var targetAttributes = ConfigureAttributes(target);
        target.SetActive(true);
        targetAttributes.TrySetBaseValue(Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset"), 100f, target);
        var health = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        targetAttributes.TrySetBaseValue(health, 100f, target);
        Assert.That(CombatHitPayloadApplier.Apply(target, payload), Is.True);
        Assert.That(targetAttributes.GetAttributeValue(health), Is.EqualTo(84.1f).Within(.0001f));
    }

    [Test]
    public void UnknownDamageSources_DoNotBorrowNormalOrSkillBonuses()
    {
        RunLevelRewards.TrySelect(Reward("NormalDamage", 3), out _);
        RunLevelRewards.TrySelect(Reward("SkillDamage", 3), out _);
        var unknown = Own(ScriptableObject.CreateInstance<AbilityDefinition>());
        var snapshot = new CombatDamageSnapshot(10f, 2f, 3f, false);
        Assert.That(CombatAttackDamageScaling.Capture(snapshot, system, new AbilitySpec(unknown)).FinalHpDamage, Is.EqualTo(10f));
        Assert.That(CombatAttackDamageScaling.Capture(snapshot, system, null).FinalHpDamage, Is.EqualTo(10f));
    }

    [Test]
    public void OddIron_PreservesFixedNoncriticalPhysicalDamageWhileItsElementBonusUsesTheAttackCategory()
    {
        var ability = Own(ScriptableObject.CreateInstance<AbilityDefinition>());
        Field<HashSet<AbilityDefinition>>(input, "knownBasicAttackAbilities").Add(ability);
        Assert.That(RunLevelRewards.TrySelect(Reward("NormalDamage", 3), out var error), Is.True, error);
        Assert.That(RunLevelRewards.TrySelect(Reward("Fire", 1), out error), Is.True, error);
        var utility = typeof(WeaponDefinition).Assembly.GetType("UnityGAS.Sample.OddIronAbilityUtility", true);
        var payload = (CombatHitPayload)utility.GetMethod("BuildFixedPayload", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { system, new AbilitySpec(ability),
                new DamagePayloadConfig { includeElementBuildUp = false, includeStaggerBuildUp = false },
                Load<GameplayEffect>("Assets/_Project/Data/Abilities/Effects/GE_Damage_Spec.asset"), null, 2f, 0f, 0f });
        Assert.That(payload.finalHpDamage, Is.EqualTo(2f));
        Assert.That(payload.isCriticalHit, Is.False);
        Assert.That(payload.elementHpDamages.Single().damage, Is.EqualTo(1.06f).Within(.0001f));
        Assert.That(payload.TotalHpDamage, Is.EqualTo(3.06f).Within(.0001f));
    }

    [Test]
    public void ReplacingMaxBonus_HidesTemporaryClamp_ButFinalRemovalClampsOnce()
    {
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
        float cap = attributes.GetCurrentValue(max);
        var bonus = new AttributeModifier(ModifierType.Flat, 2f, owner);
        attributes.TryAddModifier(max, bonus);
        attributes.TrySetCurrentValue(hp, cap + 1.5f, owner);
        int legacy = 0, raw = 0;
        var reasons = new List<AttributeChangeReason>();
        attributes.OnAttributeChanged += (def, _, _) =>
        {
            if (def != hp && def != max) return;
            legacy++;
            Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(cap));
        };
        attributes.GetAttribute(hp).OnValueChanged += (_, _) => raw++;
        attributes.OnAttributeChangedWithReason += (def, _, _, reason) =>
        {
            if (def == hp || def == max) reasons.Add(reason);
        };
        using (attributes.BeginBatch(AttributeChangeReason.ModifierRebuild))
        {
            attributes.TryRemoveModifier(max, bonus);
            Assert.That(attributes.GetBaseValue(hp), Is.EqualTo(cap + 1.5f));
            attributes.TryAddModifier(max, bonus);
        }
        Assert.That(legacy + raw + reasons.Count, Is.Zero);
        Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(cap + 1.5f));
        using (attributes.BeginBatch(AttributeChangeReason.SceneRestore))
        {
            using (attributes.BeginBatch(AttributeChangeReason.ModifierRebuild))
                attributes.TryRemoveModifier(max, bonus);
            Assert.That(legacy, Is.Zero);
        }
        Assert.That(legacy, Is.EqualTo(2));
        Assert.That(raw, Is.EqualTo(1));
        Assert.That(attributes.GetBaseValue(hp), Is.EqualTo(cap));
        CollectionAssert.AreEqual(new[] { AttributeChangeReason.SceneRestore, AttributeChangeReason.SceneRestore }, reasons);
    }

    [Test]
    public void ReentrantSubscriber_DoesNotRepeatStaleNotification()
    {
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var soul = Load<AttributeDefinition>(Attributes + "SoulHeartAttribute.asset");
        int count = 0;
        attributes.OnAttributeChanged += (def, _, _) =>
        {
            if (def == hp) attributes.TrySetCurrentValue(soul, 2f, owner);
            if (def == soul) count++;
        };
        using (attributes.BeginBatch(AttributeChangeReason.SceneRestore))
        {
            attributes.TryModifyAttributeValue(hp, -.5f, owner);
            attributes.TrySetCurrentValue(soul, 1f, owner);
        }
        Assert.That(count, Is.EqualTo(1));
        Assert.That(attributes.GetCurrentValue(soul), Is.EqualTo(2f));
    }

    [Test]
    public void CostAndClampAreNotHits_DamageAndHealingAreImmediate()
    {
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
        var growth = SelectSpecial("FutureLevelFullRestore");
        var reasons = new List<AttributeChangeReason>();
        attributes.OnAttributeChangedWithReason += (def, _, _, reason) =>
        {
            if (def == hp) reasons.Add(reason);
        };
        attributes.TryModifyAttributeValue(max, -1f, owner);
        attributes.TryModifyAttributeValue(hp, -.5f, owner, AttributeChangeReason.Cost);
        attributes.TryModifyAttributeValue(hp, .5f, owner, AttributeChangeReason.Healing);
        Assert.That(growth.json ?? "", Does.Not.Contain("\"tookDamageSinceLastLevel\":true"));
        attributes.TryModifyAttributeValue(hp, -.5f, owner, AttributeChangeReason.Damage);
        Assert.That(growth.json, Does.Contain("\"tookDamageSinceLastLevel\":true"));
        CollectionAssert.AreEqual(new[] { AttributeChangeReason.MaxClamp, AttributeChangeReason.Cost,
            AttributeChangeReason.Healing, AttributeChangeReason.Damage }, reasons);
    }

    [Test]
    public void Reset_NotifiesFinalHealthOnce_AndTinyDepletionStillNotifies()
    {
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
        attributes.TrySetCurrentValue(hp, .0005f, owner);
        var reasons = new List<AttributeChangeReason>();
        attributes.OnAttributeChangedWithReason += (def, _, _, reason) =>
        {
            if (def == hp) reasons.Add(reason);
        };
        attributes.TryModifyAttributeValue(hp, -.0005f, owner, AttributeChangeReason.Damage);
        Assert.That(attributes.GetCurrentValue(hp), Is.Zero);
        attributes.ResetToInitialData();
        Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(attributes.GetCurrentValue(max)));
        CollectionAssert.AreEqual(new[] { AttributeChangeReason.Damage, AttributeChangeReason.Initialization }, reasons);
    }

    [UnityEngine.TestTools.UnityTest]
    public System.Collections.IEnumerator SceneRestore_WaitsForItems_ThenConfirmsCurrentSnapshotWithoutReequipping()
    {
        var manager = ItemManager.Instance;
        Assert.That(manager, Is.Not.Null);
        var database = Field<ItemDatabase>(manager, "database");
        bool initialized = Field<bool>(manager, "isInitialized");
        var profile = GameDataStore.EnsureData();
        var upgrades = profile.upgradeData;
        var previous = data.pendingPlayerState;
        var transition = data.pendingTransition;
        try
        {
            var items = Load<ItemDatabase>("Assets/_Project/Data/Items/ItemDatabase.asset");
            profile.upgradeData = new UpgradeSaveData();
            items.InitializeCache();
            Set(manager, "database", items);
            Set(manager, "isInitialized", false);
            data.pendingTransition = null;
            var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
            var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
            SelectSpecial("FutureLevelFullRestore").json = "{\"maxHealthGrantCount\":2}";
            RunLevelRewards.RebuildActiveEffects();
            float cap = attributes.GetCurrentValue(max);
            attributes.TrySetCurrentValue(hp, cap - .5f, owner);
            var state = PlayerRuntimeCaptureCoordinator.CaptureAll(new PlayerSystemContext { attributeSet = attributes });
            PlayerRuntimeRegistry.Unregister(player);
            data.pendingPlayerState = state;
            var prefab = Load<GameObject>("Assets/_Project/Prefabs/Player/PF Player.prefab");
            var instance = Own(Object.Instantiate(prefab));
            var restore = instance.GetComponent<PlayerSceneRestoreBootstrapper>();
            var inventory = instance.GetComponent<WeaponInventory2D>();
            var live = instance.GetComponent<AttributeSet>();
            state.weaponInventory = inventory.CaptureInventoryState();
            state.weaponInventory.activeSlotIndex = 0;
            state.weaponInventory.slotWeaponIds[0] = items.defaultUnlockedWeapons.First(w => w != null).weaponId;
            player = instance.GetComponent<PlayerInteractor2D>();
            PlayerRuntimeRegistry.Register(player);
            var gate = Own(new GameObject("Scene entry gate")).AddComponent<PlayerSpawner>();
            gate.enabled = false;
            yield return null;
            Assert.That(gate.IsSceneEntryReady, Is.False);
            Assert.That(restore.Phase, Is.EqualTo(PlayerSceneRestoreBootstrapper.RestorePhase.Waiting));
            Assert.That(data.pendingPlayerState, Is.SameAs(state));
            Set(manager, "isInitialized", true);
            int equips = 0;
            inventory.OnInventoryChanged += () => equips++;
            var savedMax = state.attributes.Single(a => a.attributeId == max.name);
            state.attributes.Remove(savedMax);
            restore.RetryRestore();
            Assert.That(restore.Phase, Is.EqualTo(PlayerSceneRestoreBootstrapper.RestorePhase.Verifying),
                Field<string>(restore, "waitingFor"));
            Assert.That(equips, Is.GreaterThan(0));
            int firstEquipCount = equips;
            Assert.That(data.pendingPlayerState, Is.SameAs(state));
            Set(restore, "deadline", Time.unscaledTime - 1f);
            restore.TryRestorePendingState();
            Assert.That(restore.Phase, Is.EqualTo(PlayerSceneRestoreBootstrapper.RestorePhase.Failed));
            Assert.That(restore.Failure, Is.Not.Empty);
            Assert.That(gate.IsSceneEntryReady, Is.False);
            Assert.That(data.pendingPlayerState, Is.SameAs(state));
            state.attributes.Add(savedMax);
            gate.RetrySceneEntry();
            Assert.That(restore.Phase, Is.EqualTo(PlayerSceneRestoreBootstrapper.RestorePhase.Completed));
            Assert.That(gate.IsSceneEntryReady, Is.True);
            Assert.That(data.pendingPlayerState, Is.Null);
            Assert.That(inventory.ActiveWeapon.weaponId, Is.EqualTo(state.weaponInventory.slotWeaponIds[0]));
            Assert.That(live.GetCurrentValue(max), Is.EqualTo(cap));
            Assert.That(live.GetCurrentValue(hp), Is.EqualTo(cap - .5f));
            restore.RetryRestore();
            Assert.That(equips, Is.EqualTo(firstEquipCount));
        }
        finally
        {
            Set(manager, "database", database);
            Set(manager, "isInitialized", initialized);
            profile.upgradeData = upgrades;
            data.pendingPlayerState = previous;
            data.pendingTransition = transition;
        }
    }

    private LevelRewardEffectState SelectSpecial(string name)
    {
        var reward = Load<LevelRewardDefinitionSO>(Rewards + "Definitions/Reward_" + name + ".asset");
        Assert.That(RunLevelRewards.TrySelect(reward, out var error), Is.True, error);
        return data.levelProgression.selectedRewards.Last().GetOrCreateEffectState(reward.Effects[0].EffectId);
    }

    [TestCase(0f)]
    [TestCase(.5f)]
    [TestCase(3f)]
    public void FreshPlayers_PreserveHealthAndStatsAcrossRunScenes(float missing)
    {
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
        float cap = attributes.GetCurrentValue(max) + 2f;
        SelectSpecial("FutureLevelFullRestore").json = "{\"maxHealthGrantCount\":2}";
        RunLevelRewards.RebuildActiveEffects();
        Assert.That(attributes.GetCurrentValue(max), Is.EqualTo(cap));
        attributes.TrySetCurrentValue(hp, cap - missing, owner);
        var stats = new Dictionary<AttributeDefinition, float>();
        foreach (var family in new[] { "Attack", "CritChance", "CritDamage", "Evasion", "AttackSpeed",
            "MoveSpeed", "NormalDamage", "SkillDamage", "Fire", "Electric", "Poison", "Bleed" })
        {
            var reward = Reward(family, 1);
            var def = Field<AttributeDefinition>(StatIncreaseLevelRewardEffectSO.Find(reward), "attribute");
            Assert.That(RunLevelRewards.TrySelect(reward, out var error), Is.True, error);
            stats.Add(def, attributes.GetCurrentValue(def));
        }

        var transition = data.pendingTransition;
        try
        {
            foreach (string destination in new[] { "ProceduralShadowCorridor", "HeoMinSeok_Boss_Shadow",
                "Grand Hall", "ProceduralDragonCorridor" })
            {
                RunLevelRewards.RebuildActiveEffects();
                Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(cap - missing), "rebuild");
                var saved = PlayerRuntimeCaptureCoordinator.CaptureAll(new PlayerSystemContext { attributeSet = attributes });
                PlayerRuntimeRegistry.Unregister(player);
                Object.DestroyImmediate(owner);
                data.pendingTransition = new SceneTransitionContext { toScene = destination };
                var scene = SceneManager.CreateScene(destination);
                try
                {
                    CreatePlayer(scene);
                    RestoreSnapshot(saved);
                    Assert.That(attributes.GetCurrentValue(max), Is.EqualTo(cap), destination);
                    Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(cap - missing), destination);
                    foreach (var pair in stats)
                        Assert.That(attributes.GetCurrentValue(pair.Key), Is.EqualTo(pair.Value).Within(.0001f), destination + pair.Key.name);
                }
                finally
                {
                    // Unload is asynchronous; release the route name before the next test case.
                    scene.name = "RetiredHealthTest_" + scene.handle;
                    SceneManager.UnloadSceneAsync(scene);
                }
            }
        }
        finally { data.pendingTransition = transition; }
    }

    private void RestoreSnapshot(PlayerRuntimeState saved)
    {
        var resolver = owner.AddComponent<PlayerRuntimeResolverBridge>();
        Set(resolver, "restoreCatalog", Load<PlayerRuntimeRestoreCatalogSO>(
            "Assets/_Project/Data/SceneFlow/RuntimeRestore/player/PlayerRuntimeRestoreCatalog.asset"));
        resolver.RebuildCaches();
        PlayerRuntimeRestoreCoordinator.RestoreAll(saved, new PlayerSystemContext { attributeSet = attributes }, resolver);
        var utility = typeof(PlayerRuntimeRestoreCoordinator).Assembly.GetType("PlayerHealthRestoreUtility", true);
        Assert.That(utility.GetMethod("TryRestoreHealthDeficit").Invoke(null, new object[] { owner, saved, owner }), Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RestoringMissingHp_DoesNotCountAsAHit_RealDamageStillCounts(bool hitSoulHeart)
    {
        var steel = SelectSpecial("SteelTraining");
        var growth = SelectSpecial("FutureLevelFullRestore");
        var soul = Load<AttributeDefinition>(Attributes + "SoulHeartAttribute.asset");
        attributes.TrySetCurrentValue(soul, 2f, owner);
        Assert.That(attributes.GetCurrentValue(soul), Is.EqualTo(2f));
        var hp = Load<AttributeDefinition>(Attributes + "HealthAttribute.asset");
        var max = Load<AttributeDefinition>(Attributes + "MaxHealthAttribute.asset");
        float before = attributes.GetCurrentValue(hp);
        var saved = PlayerRuntimeCaptureCoordinator.CaptureAll(new PlayerSystemContext { attributeSet = attributes });
        var health = saved.attributes.Single(x => x.attributeId == hp.name);
        health.currentValue = health.baseValue = before - .5f;
        var soulSnapshot = saved.attributes.Single(x => x.attributeId == soul.name);
        soulSnapshot.currentValue = soulSnapshot.baseValue = 1f;
        saved.attributes.Single(x => x.attributeId == max.name).currentValue += .5f;
        RestoreSnapshot(saved);
        Assert.That(attributes.GetCurrentValue(hp), Is.EqualTo(before - 1f));
        Assert.That(attributes.GetCurrentValue(soul), Is.EqualTo(1f));
        Assert.That(steel.json, Does.Contain("\"damageCount\":0"));
        Assert.That(growth.json ?? "", Does.Not.Contain("\"tookDamageSinceLastLevel\":true"));
        attributes.TryModifyAttributeValue(hitSoulHeart ? soul : hp, -.5f, owner);
        Assert.That(steel.json, Does.Contain("\"damageCount\":1"));
        Assert.That(growth.json, Does.Contain("\"tookDamageSinceLastLevel\":true"));
    }

    private static AttributeSet ConfigureAttributes(GameObject target)
    {
        var attributes = target.AddComponent<AttributeSet>();
        Set(attributes, "attributeCatalog", Load<AttributeCatalogSO>(Attributes + "AttributeCatalog.asset"));
        Set(attributes, "baseInitProfile", Load<AttributeInitProfileSO>("Assets/_Project/Data/Attributes/InitProfiles/BASEAttributeInitProfile.asset"));
        Set(attributes, "overrideInitProfiles", new[] { Load<AttributeInitProfileSO>("Assets/_Project/Data/Attributes/InitProfiles/PlayerAttributeOverrideProfile.asset") });
        return attributes;
    }
    private static LevelRewardDefinitionSO Reward(string family, int tier) =>
        Load<LevelRewardDefinitionSO>(Rewards + "Definitions/Reward_Stat_" + family + "_" + tier + ".asset");
    private T Own<T>(T value) where T : Object { owned.Add(value); return value; }
    private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException(path);
    private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}
#endif
