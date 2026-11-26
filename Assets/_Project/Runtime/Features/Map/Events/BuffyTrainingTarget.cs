using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGAS;

/// <summary>Projects the run's Buffy training progress into the authored event room.</summary>
[DisallowMultipleComponent]
public sealed class BuffyTrainingTarget : MonoBehaviour, IProceduralRoomRuntimeFeature, ICombatTrainingTarget, INPCFeature
{
    private const string IntroPath = "training_intro";
    private const string FirstIntroPath = "training_first_intro";
    private const float IntroZoomSeconds = 0.32f;
    private const float GuideZoom = 0.86f;
    private const float TargetZoom = 0.65f;
    private const string CompletionPath = "training_complete";
    private const float FlashSeconds = 0.064f;
    private const float CompletionBeat = 0.5f;
    private const float MaxHealthChance = 0.08f;

    private static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");
    private static readonly int FlashMultiply = Shader.PropertyToID("_FlashMultiply");
    private static readonly Color32[] WoodColors =
    {
        new(98, 73, 76, 255), new(171, 110, 124, 255), new(212, 156, 115, 255)
    };
    private static readonly Color32[] RockColors =
    {
        new(81, 75, 101, 255), new(119, 112, 135, 255), new(164, 152, 175, 255)
    };

    private static readonly Reward[] Rewards =
    {
        new(StatId.AttackAdd, "attack", "공격력", 1, 1, false),
        new(StatId.AttackSpeedBase, "attack_speed", "공격 속도", 3, 1, true),
        new(StatId.MoveSpeedMul, "move_speed", "이동 속도", 4, 1, true),
        new(StatId.NormalMul, "normal_damage", "기본 공격 피해", 3, 1, true),
        new(StatId.SkillMul, "skill_damage", "스킬 피해", 3, 1, true),
        new(StatId.CritChanceAdd, "crit_chance", "치명타 확률", 3, 1, true),
        new(StatId.CritMultiplier, "crit_damage", "치명타 피해", 8, 4, true),
        new(StatId.EvasionAdd, "evasion", "회피율", 1, 1, true)
    };

    [SerializeField] private SpriteRenderer body;
    [SerializeField] private BoxCollider2D hurtbox;
    [SerializeField] private ParticleSystem fragments;
    [SerializeField] private DialogueTrigger guide;
    [SerializeField] private MonoBehaviour guideSpeech;
    [SerializeField] private GameFlowInputBlocker inputBlocker;
    [SerializeField] private GameObject[] legacyEquipment;
    [SerializeField] private Sprite[] crateStages;
    [SerializeField] private Sprite[] rockStages;

    private BuffyTrainingRunState progress;
    private Sprite[] stages;
    private MaterialPropertyBlock properties;
    private Coroutine impactRoutine;
    private Coroutine dialogueRoutine;
    private Coroutine introCueRoutine;
    private NPCFeatureController introFeatures;
    private System.Action<bool> introEnded;
    private int introCueIndex;
    private bool introDialogueActive;
    private bool introPortraitHidden;
    private IGameplayCameraFocusSession cameraFocus;
    private PlayerCinematicProtection protection;
    private RunTimeLimitSystem pausedTimer;

    public string FeatureName => "buffy_training_camera";

    public bool TryBindProceduralRoom(ProceduralRoomRuntimeContext context, out string failureReason)
    {
        failureReason = string.Empty;
        progress = RunSessionStore.Data?.buffyTraining;
        if (progress?.Enabled != true)
            return true;

        stages = progress.UsesRock ? rockStages : crateStages;
        if (body == null || hurtbox == null || fragments == null || guide == null || inputBlocker == null ||
            legacyEquipment == null || legacyEquipment.Length != 3 ||
            stages == null || stages.Length != (progress.UsesRock ? 4 : 3))
        {
            failureReason = "Buffy training requires the authored target, guide, equipment and stage sprites.";
            return false;
        }

        if (context?.WorldCenter is Vector3 center)
            transform.position = new Vector3(center.x, center.y, transform.position.z);

        foreach (GameObject equipment in legacyEquipment)
            if (equipment != null) equipment.SetActive(false);

        introFeatures = GetComponent<NPCFeatureController>();
        guide.SetRoomDialogueStartPath(IntroPath, introFeatures != null ? TryStartFirstIntroduction : null);
        gameObject.SetActive(true);
        ApplyStage();
        if (IsComplete)
            TryStartCompletionDialogue();
        return true;
    }

    private bool IsComplete => progress != null &&
        (progress.Hits >= stages.Length * BuffyTrainingRunState.HitsPerStage ||
         RunMapEventProgress.IsEventCompleted(RunSessionStore.Data, BuffyTrainingRunState.EventId));

    private bool IsCurrentRun => RunSessionStore.IsRunActive &&
        ReferenceEquals(progress, RunSessionStore.Data?.buffyTraining);

    private void OnEnable()
    {
        RunSessionStore.OnRunEnded += HandleRunEnded;
        if (stages != null && IsComplete)
            TryStartCompletionDialogue();
    }

    private void OnDisable()
    {
        RunSessionStore.OnRunEnded -= HandleRunEnded;
        FinishFirstIntroduction(false);
        if (impactRoutine != null) StopCoroutine(impactRoutine);
        if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
        impactRoutine = null;
        dialogueRoutine = null;
        SetFlash(0f);
        if (fragments != null)
            fragments.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ReleaseDialogueControl();
    }

    private void HandleRunEnded(RunEndReason reason) => gameObject.SetActive(false);

    private bool TryStartFirstIntroduction(IPlayerInteractor player, System.Action<bool> onEnded)
    {
        if (!CanContinueDialogue || IsComplete || dialogueRoutine != null || player?.Transform == null ||
            guide.NpcData == null || guide.NpcData.PrimaryInk == null)
            return false;

        introEnded = onEnded;
        introCueIndex = 0;
        dialogueRoutine = StartCoroutine(PlayFirstIntroduction(player.Transform));
        return true;
    }

    private bool CanContinueDialogue => isActiveAndEnabled && IsCurrentRun && !SceneTransitionPlayback.IsTransitionActive;

    private IEnumerator PlayFirstIntroduction(Transform player)
    {
        yield return null;
        bool completed = false;
        try
        {
            if (!CanContinueDialogue || player == null || DialoguePlayback.IsPlaying)
                yield break;

            AcquireDialogueControl(player);
            yield return FocusIntroduction(guide.transform, GuideZoom);
            if (!CanContinueDialogue)
                yield break;

            bool closed = false;
            bool normalClose = false;
            NPCData npc = guide.NpcData;
            bool started = DialoguePlayback.TryStartDialogueSequence(
                new[] { new DialogueStorySegment(npc.PrimaryInk, FirstIntroPath) },
                new List<NPCData> { npc }, introFeatures,
                new DialoguePresentationOptions(onEnded: success =>
                {
                    introDialogueActive = false;
                    normalClose = success;
                    closed = true;
                }));
            introDialogueActive = started && !closed;
            if (!started)
                yield break;

            while (!closed && CanContinueDialogue && player != null)
                yield return null;
            if (!closed || !CanContinueDialogue || player == null)
                yield break;

            yield return RestoreCameraToPlayer(player);
            completed = normalClose && CanContinueDialogue;
        }
        finally
        {
            FinishFirstIntroduction(completed);
            ReleaseDialogueControl();
            dialogueRoutine = null;
        }
    }

    public void Execute(System.Action onComplete)
    {
        if (!introDialogueActive || introCueIndex >= 2 || !CanContinueDialogue)
        {
            onComplete?.Invoke();
            return;
        }

        introCueRoutine = StartCoroutine(PlayIntroductionCue(introCueIndex++ == 0, onComplete));
    }

    private IEnumerator PlayIntroductionCue(bool showTarget, System.Action onComplete)
    {
        if (showTarget)
        {
            bool hidden = false;
            introPortraitHidden = true;
            DialoguePlayback.SetPortraitsHiddenForCameraDialogue(true);
            DialoguePlayback.SetUpperPanelHiddenForCameraDialogue(true, () => hidden = true);
            while (!hidden && CanContinueDialogue && introDialogueActive)
                yield return null;
        }

        if (CanContinueDialogue && introDialogueActive)
            yield return FocusIntroduction(showTarget ? body.transform : guide.transform, showTarget ? TargetZoom : GuideZoom);

        if (CanContinueDialogue && introDialogueActive)
        {
            if (!showTarget) RestoreIntroductionPortrait();
            onComplete?.Invoke();
        }
        introCueRoutine = null;
    }

    private IEnumerator FocusIntroduction(Transform target, float zoom)
    {
        if (cameraFocus == null || target == null)
            yield break;

        cameraFocus.SetTarget(target);
        if (cameraFocus.HasOrthographicSize)
        {
            float initialSize = cameraFocus.CurrentOrthographicSize;
            float targetSize = cameraFocus.CachedOrthographicSize * zoom;
            for (float elapsed = 0f; elapsed < IntroZoomSeconds && CanContinueDialogue; elapsed += Time.unscaledDeltaTime)
            {
                cameraFocus.SetOrthographicSize(Mathf.SmoothStep(initialSize, targetSize, elapsed / IntroZoomSeconds));
                yield return null;
            }
            if (!CanContinueDialogue) yield break;
            cameraFocus.SetOrthographicSize(targetSize);
        }
        yield return cameraFocus.WaitForSettle(target);
    }

    private void FinishFirstIntroduction(bool completed)
    {
        if (introCueRoutine != null) StopCoroutine(introCueRoutine);
        introCueRoutine = null;
        RestoreIntroductionPortrait();
        if (introDialogueActive)
        {
            introDialogueActive = false;
            introFeatures?.RequestDialogueExit?.Invoke();
        }

        var onEnded = introEnded;
        introEnded = null;
        onEnded?.Invoke(completed);
    }

    private void RestoreIntroductionPortrait()
    {
        if (!introPortraitHidden) return;
        introPortraitHidden = false;
        DialoguePlayback.SetUpperPanelHiddenForCameraDialogue(false);
        DialoguePlayback.SetPortraitsHiddenForCameraDialogue(false);
    }

    public bool TryReceiveAttackContact(AbilitySystem source, AbilitySpec spec, HitStopActivation activation, Vector3 position)
    {
        Transform player = PlayerRuntimeRegistry.GetPlayerTransform();
        if (!isActiveAndEnabled || !IsCurrentRun || IsComplete || player == null ||
            source.transform != player || spec?.Definition == null || activation == null ||
            !source.TryGetComponent(out ICombatAttackKindSource attackSource) ||
            !attackSource.TryGetAttackKind(spec.Definition, out DamageAttackKind kind) ||
            kind != DamageAttackKind.Normal || progress.CountedAttacks.Contains(activation))
            return false;

        int nextHit = progress.Hits + 1;
        bool stageChanged = nextHit % BuffyTrainingRunState.HitsPerStage == 0;
        Reward reward = default;
        int amount = 0;
        if (stageChanged && !TryGrantStageReward(source, out reward, out amount))
            return false;

        progress.CountedAttacks.Add(activation);
        progress.Hits = nextHit;
        bool complete = IsComplete;
        bool maxHealthGranted = false;
        if (complete)
        {
            hurtbox.enabled = false;
            RunMapEventProgress.MarkEventCompleted(RunSessionStore.Data, BuffyTrainingRunState.EventId);
            maxHealthGranted = Random.value < MaxHealthChance && TryAddBaseValue(source, StatId.MaxHealth, 1f);
        }

        if (stageChanged) ShowReward(player, reward.Key, reward.Fallback, amount, reward.IsPercent, 1f);
        if (maxHealthGranted) ShowReward(player, "max_health", "최대 체력", 1, false, 1.35f);

        Vector2 direction = (transform.position - player.position).normalized;
        CameraShakePlayback.Play(new CameraShakeRequest(
            complete ? 0.27f : stageChanged ? 0.12f : 0.07f,
            direction, gameObject, debugReason: "Buffy training"));

        if (impactRoutine != null) StopCoroutine(impactRoutine);
        impactRoutine = StartCoroutine(PlayImpact(position, direction, stageChanged, complete));
        if (complete)
            TryStartCompletionDialogue();
        return true;
    }

    private bool TryGrantStageReward(AbilitySystem source, out Reward reward, out int amount)
    {
        reward = Rewards[Random.Range(0, Rewards.Length)];
        amount = reward.Minimum + reward.Step * Random.Range(0, 3);
        return TryAddBaseValue(source, reward.Stat, reward.IsPercent ? amount / 100f : amount);
    }

    private bool TryAddBaseValue(AbilitySystem source, StatId stat, float amount)
    {
        var bindings = source.DamageProfile != null ? source.DamageProfile.GetStatBindings() : null;
        var attributes = source.AttributeSet;
        if (bindings != null && attributes != null && bindings.TryGetBinding(stat, out var binding) &&
            binding.attribute != null && attributes.GetAttribute(binding.attribute) != null &&
            attributes.TrySetBaseValue(binding.attribute, attributes.GetBaseValue(binding.attribute) + amount, this))
            return true;

        Debug.LogWarning($"[BuffyTraining] Could not grant {stat}.", this);
        return false;
    }

    private static void ShowReward(Transform player, string key, string fallback, int amount, bool percent, float height)
    {
        string name = GameText.Get("buffy.training.stat." + key, fallback);
        string message = percent
            ? GameText.Format("buffy.training.reward_percent", "{0} {1}% 상승", name, amount)
            : GameText.Format("buffy.training.reward_flat", "{0} {1} 상승", name, amount);
        DamagePopupPlayback.ShowText($"<color=#FFF1B5>{message}</color>", player.position + Vector3.up * height);
    }

    private IEnumerator PlayImpact(Vector3 position, Vector2 direction, bool stageChanged, bool complete)
    {
        SetFlash(1f);
        if (!stageChanged)
            EmitFragments(position, direction, false, false);
        yield return new WaitForSecondsRealtime(FlashSeconds);
        SetFlash(0f);
        ApplyStage();
        if (stageChanged)
            EmitFragments(complete ? transform.position + Vector3.up * 0.45f : position, direction, true, complete);
        impactRoutine = null;
    }

    private void SetFlash(float amount)
    {
        if (body == null) return;
        properties ??= new MaterialPropertyBlock();
        body.GetPropertyBlock(properties);
        properties.SetFloat(FlashAmount, amount);
        properties.SetFloat(FlashMultiply, 1f);
        body.SetPropertyBlock(properties);
    }

    private void ApplyStage()
    {
        bool complete = IsComplete;
        body.enabled = !complete;
        hurtbox.enabled = !complete;
        if (complete)
            return;

        int stage = progress.Hits / BuffyTrainingRunState.HitsPerStage;
        Sprite sprite = stages[stage];
        body.sprite = sprite;
        Bounds shape = sprite.bounds;
        hurtbox.offset = shape.center;
        hurtbox.size = shape.size;
    }

    private void EmitFragments(Vector3 position, Vector2 direction, bool stageChanged, bool complete)
    {
        if (!fragments.isPlaying) fragments.Play(false);
        if (position == Vector3.zero) position = transform.position + Vector3.up * 0.45f;
        bool rock = progress.UsesRock;
        Color32[] colors = rock ? RockColors : WoodColors;
        int count = complete ? 29 : stageChanged ? 14 : 6;
        float strength = complete ? 1.85f : stageChanged ? 1.2f : 0.72f;
        float forward = Mathf.Atan2(direction.y, direction.x);
        for (int i = 0; i < count; i++)
        {
            float angle = complete ? (i + Random.value) * Mathf.PI * 2f / count : forward + Random.Range(-1.2f, 1.2f);
            float size = (complete && i < 8 ? Random.Range(4, 7) : Random.Range(2, 5)) / 24f;
            Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Random.Range(0.75f, 2f) * strength);
            var particle = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startColor = colors[Random.Range(0, colors.Length)],
                startSize3D = new Vector3(size * (rock ? 1f : 1.5f), size * (rock ? 0.84f : 0.46f), 1f),
                rotation = Random.Range(0, 4) * 90f,
                startLifetime = Random.Range(0.35f, complete ? 0.9f : 0.62f)
            };
            fragments.Emit(particle, 1);
        }
    }

    private void TryStartCompletionDialogue()
    {
        if (!isActiveAndEnabled || !IsCurrentRun || progress.DialogueCompleted || dialogueRoutine != null ||
            progress.Hits != stages.Length * BuffyTrainingRunState.HitsPerStage)
            return;

        dialogueRoutine = StartCoroutine(PlayCompletionDialogue());
    }

    private IEnumerator PlayCompletionDialogue()
    {
        yield return new WaitForSecondsRealtime(CompletionBeat);
        try
        {
            if (!IsCurrentRun || SceneTransitionPlayback.IsTransitionActive ||
                (RunTimeLimitSystem.Instance != null && RunTimeLimitSystem.Instance.IsExpired))
                yield break;

            if (progress.UsesRock)
            {
                progress.DialogueCompleted = true;
                (guideSpeech as ISpeechBubblePlayback)?.Speak(GameText.Get(
                    "buffy.training.rock_complete", "허! 마지막 한 방은 제법이더군!"));
                yield break;
            }

            // A gain already accepted before an interrupted close still belongs to this run.
            if (RunSessionStore.Data.affectionGainNpcIds?.Contains(BuffyTrainingRunState.BuffyNpcId) == true)
            {
                progress.DialogueCompleted = true;
                yield break;
            }

            while (IsCurrentRun && DialoguePlayback.IsPlaying && !SceneTransitionPlayback.IsTransitionActive)
                yield return null;

            var player = PlayerRuntimeRegistry.GetPlayerTransform();
            var npc = guide.NpcData;
            if (!IsCurrentRun || SceneTransitionPlayback.IsTransitionActive || player == null ||
                npc == null || npc.PrimaryInk == null || !DialoguePlayback.HasActiveController)
                yield break;

            AcquireDialogueControl(player);
            if (cameraFocus != null)
            {
                cameraFocus.SetTarget(guide.transform);
                yield return cameraFocus.WaitForSettle(guide.transform);
            }

            if (!IsCurrentRun || SceneTransitionPlayback.IsTransitionActive)
                yield break;

            bool closed = false;
            bool completed = false;
            if (!DialoguePlayback.TryStartDialogueSequence(
                new[] { new DialogueStorySegment(npc.PrimaryInk, CompletionPath) },
                new List<NPCData> { npc },
                new DialoguePresentationOptions(onEnded: normalClose =>
                {
                    completed = normalClose;
                    closed = true;
                })))
                yield break;

            while (!closed && IsCurrentRun && !SceneTransitionPlayback.IsTransitionActive)
                yield return null;
            if (!IsCurrentRun || SceneTransitionPlayback.IsTransitionActive)
                yield break;

            if (completed) progress.DialogueCompleted = true;
            yield return RestoreCameraToPlayer(player);
        }
        finally
        {
            ReleaseDialogueControl();
            dialogueRoutine = null;
        }
    }

    private void AcquireDialogueControl(Transform player)
    {
        inputBlocker.Acquire();
        protection = player.GetComponent<PlayerCinematicProtection>();
        if (protection == null) protection = player.gameObject.AddComponent<PlayerCinematicProtection>();
        protection.Acquire(this);
        pausedTimer = RunTimeLimitSystem.Instance;
        pausedTimer?.SetExternalPause(this, true);
        cameraFocus = GameplayCameraFocusPlayback.Capture(this);
    }

    private IEnumerator RestoreCameraToPlayer(Transform player)
    {
        if (cameraFocus == null) yield break;
        cameraFocus.Restore(player);
        yield return cameraFocus.WaitForSettle(player);
        cameraFocus = null;
    }

    private void ReleaseDialogueControl()
    {
        cameraFocus?.Restore(PlayerRuntimeRegistry.GetPlayerTransform());
        cameraFocus = null;
        if (protection != null) protection.Release(this);
        protection = null;
        if (pausedTimer != null) pausedTimer.SetExternalPause(this, false);
        pausedTimer = null;
        if (inputBlocker != null) inputBlocker.Release();
    }

    private readonly struct Reward
    {
        public readonly StatId Stat;
        public readonly string Key;
        public readonly string Fallback;
        public readonly int Minimum;
        public readonly int Step;
        public readonly bool IsPercent;

        public Reward(StatId stat, string key, string fallback, int minimum, int step, bool isPercent)
        {
            Stat = stat;
            Key = key;
            Fallback = fallback;
            Minimum = minimum;
            Step = step;
            IsPercent = isPercent;
        }
    }
}
