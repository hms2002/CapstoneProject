using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public static class DialogueTextAnimationUtility
{
    public static DialogueTextRevealPlan BuildPlan(
        string rawText,
        DialogueTextAnimationProfileSO textAnimationProfile = null)
    {
        return DialogueTextRevealUtility.BuildPlan(rawText, textAnimationProfile);
    }

    public static bool TryParseAnimType(string value, out DialogueAnimType animType)
    {
        return DialogueTextRevealUtility.TryParseAnimType(value, out animType);
    }

    public static DialogueTextRevealProfile ResolveProfile(DialogueAnimType animType)
    {
        return DialogueTextRevealUtility.ResolveProfile(animType);
    }

    public static float GetPauseBeforeCharacter(DialogueTextRevealPlan plan, int visibleCharacterIndex)
    {
        return DialogueTextRevealUtility.GetPauseBeforeCharacter(plan, visibleCharacterIndex);
    }

    public static float GetPostCharacterDelay(
        DialogueTextRevealProfile profile,
        TMP_TextInfo textInfo,
        int visibleCharacterIndex)
    {
        return DialogueTextRevealUtility.GetPostCharacterDelay(profile, textInfo, visibleCharacterIndex);
    }

    public static bool HasTextEffects(DialogueTextRevealPlan plan)
    {
        return DialogueTextRevealUtility.HasTextEffects(plan);
    }

    public static float GetTextEffectSettleSeconds(
        DialogueTextRevealPlan plan,
        DialogueTextAnimationProfileSO textAnimationProfile = null)
    {
        return DialogueTextRevealUtility.GetTextEffectSettleSeconds(plan, textAnimationProfile);
    }

    public static void ApplyTextEffects(
        TMP_Text text,
        DialogueTextRevealPlan plan,
        int visibleCharacterCount,
        float elapsedSeconds,
        DialogueTextAnimationProfileSO textAnimationProfile = null)
    {
        DialogueTextRevealUtility.ApplyTextEffects(
            text,
            plan,
            visibleCharacterCount,
            elapsedSeconds,
            default(DialogueTextImpactState),
            textAnimationProfile);
    }

    public static void ApplyTextEffects(
        TMP_Text text,
        DialogueTextRevealPlan plan,
        int visibleCharacterCount,
        float elapsedSeconds,
        DialogueTextImpactState impactState,
        DialogueTextAnimationProfileSO textAnimationProfile = null)
    {
        DialogueTextRevealUtility.ApplyTextEffects(
            text,
            plan,
            visibleCharacterCount,
            elapsedSeconds,
            impactState,
            textAnimationProfile);
    }

    public static void ResetTextEffects(TMP_Text text)
    {
        DialogueTextRevealUtility.ResetTextEffects(text);
    }
}

// 책임: 대사 텍스트 특정 문자 위치에서 적용할 inline pause 시간을 보관한다.
public readonly struct DialogueInlinePause
{
    public DialogueInlinePause(int characterIndex, float seconds)
    {
        CharacterIndex = Mathf.Max(0, characterIndex);
        Seconds = Mathf.Max(0f, seconds);
    }

    public int CharacterIndex { get; }
    public float Seconds { get; }
}

public enum DialogueTextEffectType
{
    Shake,
    Tremble,
    Punch,
    Wave,
    Float,
    RandomSize,
    SlowShake
}

// 책임: 대사 텍스트 효과가 적용될 문자 범위와 효과 파라미터를 보관한다.
public readonly struct DialogueTextEffectRange
{
    public DialogueTextEffectRange(
        int startCharacterIndex,
        int endCharacterIndex,
        DialogueTextEffectType effectType,
        float randomSizeMinScale = 1f,
        float randomSizeMaxScale = 1f,
        float randomSizeClampMinScale = 0.8f,
        float randomSizeClampMaxScale = 1.2f)
    {
        float clampMin = Mathf.Max(0.01f, Mathf.Min(randomSizeClampMinScale, randomSizeClampMaxScale));
        float clampMax = Mathf.Max(clampMin, Mathf.Max(randomSizeClampMinScale, randomSizeClampMaxScale));
        StartCharacterIndex = Mathf.Max(0, startCharacterIndex);
        EndCharacterIndex = Mathf.Max(StartCharacterIndex, endCharacterIndex);
        EffectType = effectType;
        RandomSizeMinScale = Mathf.Clamp(Mathf.Min(randomSizeMinScale, randomSizeMaxScale), clampMin, clampMax);
        RandomSizeMaxScale = Mathf.Clamp(Mathf.Max(randomSizeMinScale, randomSizeMaxScale), clampMin, clampMax);
    }

    public int StartCharacterIndex { get; }
    public int EndCharacterIndex { get; }
    public DialogueTextEffectType EffectType { get; }
    public float RandomSizeMinScale { get; }
    public float RandomSizeMaxScale { get; }

    public bool Contains(int characterIndex)
    {
        return characterIndex >= StartCharacterIndex && characterIndex < EndCharacterIndex;
    }
}

// 책임: 태그를 제거한 표시 문자열과 inline pause/effect 범위를 묶어 전달한다.
public readonly struct DialogueTextRevealPlan
{
    public DialogueTextRevealPlan(
        string displayText,
        List<DialogueInlinePause> pauses,
        List<DialogueTextEffectRange> effects)
    {
        DisplayText = displayText ?? string.Empty;
        Pauses = pauses ?? new List<DialogueInlinePause>();
        Effects = effects ?? new List<DialogueTextEffectRange>();
    }

    public string DisplayText { get; }
    public List<DialogueInlinePause> Pauses { get; }
    public List<DialogueTextEffectRange> Effects { get; }
}

// 책임: 대사 타입별 문자 출력 지연과 문장부호 pause 배율을 보관한다.
public readonly struct DialogueTextRevealProfile
{
    public DialogueTextRevealProfile(float characterDelay, float punctuationPauseScale)
    {
        CharacterDelay = Mathf.Max(0f, characterDelay);
        PunctuationPauseScale = Mathf.Max(0f, punctuationPauseScale);
    }

    public float CharacterDelay { get; }
    public float PunctuationPauseScale { get; }
}

// 책임: 대사 충격 연출의 시작 시간, 지속 시간, 문자 흔들림 파라미터를 보관한다.
public readonly struct DialogueTextImpactState
{
    public DialogueTextImpactState(
        float startTime,
        float duration,
        float settleDuration,
        float characterImpactOffset,
        int vibrato,
        float randomness)
    {
        StartTime = startTime;
        Duration = Mathf.Max(0f, duration);
        SettleDuration = Mathf.Max(0f, settleDuration);
        CharacterImpactOffset = Mathf.Max(0f, characterImpactOffset);
        Vibrato = Mathf.Max(1, vibrato);
        Randomness = Mathf.Max(0f, randomness);
    }

    public float StartTime { get; }
    public float Duration { get; }
    public float SettleDuration { get; }
    public float CharacterImpactOffset { get; }
    public int Vibrato { get; }
    public float Randomness { get; }

    public float TotalDuration => Duration + SettleDuration;

    public bool IsActiveAt(float elapsedSeconds)
    {
        return CharacterImpactOffset > 0f &&
               TotalDuration > 0f &&
               elapsedSeconds >= StartTime &&
               elapsedSeconds < StartTime + TotalDuration;
    }

    public float ResolveEnvelope(float elapsedSeconds)
    {
        if (!IsActiveAt(elapsedSeconds))
            return 0f;

        float normalized = Mathf.Clamp01((elapsedSeconds - StartTime) / TotalDuration);
        return 1f - Mathf.SmoothStep(0f, 1f, normalized);
    }
}

// 책임: 대사 원문 태그를 표시 문자열, pause, 텍스트 효과 계획으로 파싱하고 적용한다.
public static class DialogueTextRevealUtility
{
    private const string PauseTagPrefix = "[pause=";

    // 책임: 파싱 중 아직 닫히지 않은 텍스트 효과 태그의 시작 위치와 랜덤 크기 값을 보관한다.
    private readonly struct ActiveEffectTag
    {
        public ActiveEffectTag(
            DialogueTextEffectType effectType,
            int startCharacterIndex,
            float randomSizeMinScale,
            float randomSizeMaxScale)
        {
            EffectType = effectType;
            StartCharacterIndex = startCharacterIndex;
            RandomSizeMinScale = randomSizeMinScale;
            RandomSizeMaxScale = randomSizeMaxScale;
        }

        public DialogueTextEffectType EffectType { get; }
        public int StartCharacterIndex { get; }
        public float RandomSizeMinScale { get; }
        public float RandomSizeMaxScale { get; }
    }

    public static DialogueTextRevealPlan BuildPlan(string rawText)
    {
        return BuildPlan(rawText, null);
    }

    public static DialogueTextRevealPlan BuildPlan(
        string rawText,
        DialogueTextAnimationProfileSO textAnimationProfile)
    {
        if (string.IsNullOrEmpty(rawText))
        {
            return new DialogueTextRevealPlan(
                string.Empty,
                new List<DialogueInlinePause>(),
                new List<DialogueTextEffectRange>());
        }

        DialogueTextAnimationProfileSO profile =
            DialogueTextAnimationProfileSO.Resolve(textAnimationProfile);
        System.Text.StringBuilder displayBuilder = new System.Text.StringBuilder(rawText.Length);
        List<DialogueInlinePause> pauses = new List<DialogueInlinePause>();
        List<DialogueTextEffectRange> effects = new List<DialogueTextEffectRange>();
        List<ActiveEffectTag> activeEffects = new List<ActiveEffectTag>();
        int visibleCharacterIndex = 0;

        for (int i = 0; i < rawText.Length;)
        {
            if (TryReadPauseTag(rawText, i, out int consumed, out float pauseSeconds))
            {
                pauses.Add(new DialogueInlinePause(visibleCharacterIndex, pauseSeconds));
                i += consumed;
                continue;
            }

            if (TryReadEffectTag(
                    rawText,
                    i,
                    visibleCharacterIndex,
                    activeEffects,
                    effects,
                    profile,
                    out consumed))
            {
                i += consumed;
                continue;
            }

            char c = rawText[i];
            if (c == '<' && TryCopyRichTextTag(rawText, i, displayBuilder, out consumed))
            {
                i += consumed;
                continue;
            }

            displayBuilder.Append(c);
            visibleCharacterIndex++;
            i++;
        }

        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ActiveEffectTag activeEffect = activeEffects[i];
            if (visibleCharacterIndex > activeEffect.StartCharacterIndex)
            {
                effects.Add(new DialogueTextEffectRange(
                    activeEffect.StartCharacterIndex,
                    visibleCharacterIndex,
                    activeEffect.EffectType,
                    activeEffect.RandomSizeMinScale,
                    activeEffect.RandomSizeMaxScale,
                    profile.RandomSize.ClampMinScale,
                    profile.RandomSize.ClampMaxScale));
            }
        }

        return new DialogueTextRevealPlan(displayBuilder.ToString(), pauses, effects);
    }

    public static bool TryParseAnimType(string value, out DialogueAnimType animType)
    {
        animType = DialogueAnimType.Normal;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        switch (value.Trim().ToLowerInvariant())
        {
            case "normal":
                animType = DialogueAnimType.Normal;
                return true;
            case "slow":
                animType = DialogueAnimType.Slow;
                return true;
            case "angry":
                animType = DialogueAnimType.Angry;
                return true;
            case "whisper":
                animType = DialogueAnimType.Whisper;
                return true;
            case "cold":
                animType = DialogueAnimType.Cold;
                return true;
            default:
                return false;
        }
    }

    public static DialogueTextRevealProfile ResolveProfile(DialogueAnimType animType)
    {
        return animType switch
        {
            DialogueAnimType.Slow => new DialogueTextRevealProfile(0.045f, 1.3f),
            DialogueAnimType.Angry => new DialogueTextRevealProfile(0.016f, 0.8f),
            DialogueAnimType.Whisper => new DialogueTextRevealProfile(0.04f, 1.2f),
            DialogueAnimType.Cold => new DialogueTextRevealProfile(0.025f, 0.65f),
            _ => new DialogueTextRevealProfile(0.03f, 1f),
        };
    }

    public static float GetPauseBeforeCharacter(DialogueTextRevealPlan plan, int visibleCharacterIndex)
    {
        if (plan.Pauses == null || plan.Pauses.Count == 0)
            return 0f;

        float total = 0f;
        for (int i = 0; i < plan.Pauses.Count; i++)
        {
            DialogueInlinePause pause = plan.Pauses[i];
            if (pause.CharacterIndex == visibleCharacterIndex)
                total += pause.Seconds;
        }

        return total;
    }

    public static float GetPostCharacterDelay(
        DialogueTextRevealProfile profile,
        TMP_TextInfo textInfo,
        int visibleCharacterIndex)
    {
        if (textInfo == null || visibleCharacterIndex < 0 || visibleCharacterIndex >= textInfo.characterCount)
            return profile.CharacterDelay;

        TMP_CharacterInfo characterInfo = textInfo.characterInfo[visibleCharacterIndex];
        char c = characterInfo.character;
        if (char.IsWhiteSpace(c))
            return profile.CharacterDelay;

        float punctuationPause = ResolvePunctuationPause(textInfo, visibleCharacterIndex, c);
        return profile.CharacterDelay + punctuationPause * profile.PunctuationPauseScale;
    }

    public static bool HasTextEffects(DialogueTextRevealPlan plan)
    {
        return plan.Effects != null && plan.Effects.Count > 0;
    }

    public static float GetTextEffectSettleSeconds(DialogueTextRevealPlan plan)
    {
        return GetTextEffectSettleSeconds(plan, null);
    }

    public static float GetTextEffectSettleSeconds(
        DialogueTextRevealPlan plan,
        DialogueTextAnimationProfileSO textAnimationProfile)
    {
        DialogueTextAnimationProfileSO profile =
            DialogueTextAnimationProfileSO.Resolve(textAnimationProfile);
        return HasTextEffects(plan) ? profile.TextEffectSettleSeconds : 0f;
    }

    public static void ApplyTextEffects(
        TMP_Text text,
        DialogueTextRevealPlan plan,
        int visibleCharacterCount,
        float elapsedSeconds)
    {
        ApplyTextEffects(
            text,
            plan,
            visibleCharacterCount,
            elapsedSeconds,
            default(DialogueTextImpactState),
            null);
    }

    public static void ApplyTextEffects(
        TMP_Text text,
        DialogueTextRevealPlan plan,
        int visibleCharacterCount,
        float elapsedSeconds,
        DialogueTextImpactState impactState)
    {
        ApplyTextEffects(
            text,
            plan,
            visibleCharacterCount,
            elapsedSeconds,
            impactState,
            null);
    }

    public static void ApplyTextEffects(
        TMP_Text text,
        DialogueTextRevealPlan plan,
        int visibleCharacterCount,
        float elapsedSeconds,
        DialogueTextImpactState impactState,
        DialogueTextAnimationProfileSO textAnimationProfile)
    {
        bool hasInlineEffects = HasTextEffects(plan);
        bool hasImpact = impactState.IsActiveAt(elapsedSeconds);
        if (text == null || (!hasInlineEffects && !hasImpact))
            return;

        DialogueTextAnimationProfileSO profile =
            DialogueTextAnimationProfileSO.Resolve(textAnimationProfile);
        text.ForceMeshUpdate();

        TMP_TextInfo textInfo = text.textInfo;
        if (textInfo == null || textInfo.characterCount <= 0)
            return;

        int clampedVisibleCount = Mathf.Clamp(visibleCharacterCount, 0, textInfo.characterCount);
        for (int i = 0; i < clampedVisibleCount; i++)
        {
            TMP_CharacterInfo characterInfo = textInfo.characterInfo[i];
            if (!characterInfo.isVisible)
                continue;

            Vector3 offset = Vector3.zero;
            float scale = 1f;

            if (hasInlineEffects)
            {
                for (int effectIndex = 0; effectIndex < plan.Effects.Count; effectIndex++)
                {
                    DialogueTextEffectRange range = plan.Effects[effectIndex];
                    if (!range.Contains(i))
                        continue;

                    AccumulateTextEffect(range, i, elapsedSeconds, profile, ref offset, ref scale);
                }
            }

            if (hasImpact)
                AccumulateImpactEffect(impactState, i, elapsedSeconds, ref offset);

            if (offset == Vector3.zero && Mathf.Approximately(scale, 1f))
                continue;

            ApplyCharacterTransform(textInfo, characterInfo, offset, scale);
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    public static void ResetTextEffects(TMP_Text text)
    {
        if (text == null)
            return;

        text.ForceMeshUpdate();
        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    private static float ResolvePunctuationPause(TMP_TextInfo textInfo, int visibleCharacterIndex, char c)
    {
        if (c == '\u2026')
            return 0.45f;

        if (c == '.')
        {
            bool previousDot = visibleCharacterIndex > 0 &&
                               textInfo.characterInfo[visibleCharacterIndex - 1].character == '.';
            bool nextDot = visibleCharacterIndex + 1 < textInfo.characterCount &&
                           textInfo.characterInfo[visibleCharacterIndex + 1].character == '.';

            if (previousDot && !nextDot)
                return 0.45f;

            if (nextDot || previousDot)
                return 0f;

            return 0.2f;
        }

        return c switch
        {
            ',' or ':' or ';' or '\uFF0C' or '\u3001' => 0.12f,
            '?' or '\uFF1F' => 0.2f,
            '!' or '\uFF01' => 0.15f,
            '\u3002' => 0.2f,
            _ => 0f,
        };
    }

    private static void AccumulateTextEffect(
        DialogueTextEffectRange range,
        int characterIndex,
        float elapsedSeconds,
        DialogueTextAnimationProfileSO textAnimationProfile,
        ref Vector3 offset,
        ref float scale)
    {
        switch (range.EffectType)
        {
            case DialogueTextEffectType.Shake:
            {
                Vector2 motion = textAnimationProfile.Shake.Evaluate(elapsedSeconds, characterIndex);
                offset.x += motion.x;
                offset.y += motion.y;
                break;
            }

            case DialogueTextEffectType.Tremble:
            {
                Vector2 motion = textAnimationProfile.Tremble.Evaluate(elapsedSeconds, characterIndex);
                offset.x += motion.x;
                offset.y += motion.y;
                break;
            }

            case DialogueTextEffectType.Punch:
            {
                PunchMotionSettings settings = textAnimationProfile.Punch;
                float pulse = settings.EvaluatePulse(elapsedSeconds, characterIndex);
                scale *= 1f + pulse * settings.ScaleAmplitude;
                offset.y += pulse * settings.VerticalAmplitude;
                break;
            }

            case DialogueTextEffectType.Wave:
                offset.y += textAnimationProfile.Wave.EvaluateOffsetY(elapsedSeconds, characterIndex);
                break;

            case DialogueTextEffectType.Float:
                offset.y += textAnimationProfile.Float.EvaluateOffsetY(elapsedSeconds, characterIndex);
                break;

            case DialogueTextEffectType.RandomSize:
                scale *= ResolveRandomSizeScale(range, characterIndex);
                break;

            case DialogueTextEffectType.SlowShake:
            {
                Vector2 motion = textAnimationProfile.SlowShake.Evaluate(elapsedSeconds, characterIndex);
                offset.x += motion.x;
                offset.y += motion.y;
                break;
            }
        }
    }

    private static void AccumulateImpactEffect(
        DialogueTextImpactState impactState,
        int characterIndex,
        float elapsedSeconds,
        ref Vector3 offset)
    {
        float envelope = impactState.ResolveEnvelope(elapsedSeconds);
        if (envelope <= 0f)
            return;

        float localTime = Mathf.Max(0f, elapsedSeconds - impactState.StartTime);
        float activeDuration = Mathf.Max(impactState.Duration, 0.0001f);
        float samplePosition = Mathf.Clamp01(localTime / activeDuration) * impactState.Vibrato;
        int sampleIndex = Mathf.FloorToInt(samplePosition);
        float sampleBlend = Mathf.SmoothStep(0f, 1f, samplePosition - sampleIndex);
        Vector2 currentSample = ResolveShakeSample(characterIndex, sampleIndex, impactState.Randomness);
        Vector2 nextSample = ResolveShakeSample(characterIndex, sampleIndex + 1, impactState.Randomness);
        Vector2 shakeOffset = Vector2.Lerp(currentSample, nextSample, sampleBlend) *
                              impactState.CharacterImpactOffset *
                              envelope;

        offset.x += shakeOffset.x;
        offset.y += shakeOffset.y;
    }

    private static float Hash01(int seed)
    {
        float value = Mathf.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
        return value - Mathf.Floor(value);
    }

    private static float HashSigned(int seed)
    {
        return Hash01(seed) * 2f - 1f;
    }

    private static Vector2 ResolveShakeSample(int characterIndex, int sampleIndex, float randomness)
    {
        int randomnessSeed = Mathf.RoundToInt(randomness * 10f);
        int baseSeed = characterIndex * 73856093 ^ sampleIndex * 19349663 ^ randomnessSeed * 83492791;
        Vector2 direction = new Vector2(
            HashSigned(baseSeed + 17),
            HashSigned(baseSeed + 53));

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;
        else
            direction.Normalize();

        float magnitude = Mathf.Lerp(0.55f, 1f, Hash01(baseSeed + 89));
        return direction * magnitude;
    }

    private static float ResolveRandomSizeScale(DialogueTextEffectRange range, int characterIndex)
    {
        int seed = unchecked(
            characterIndex * 73856093 ^
            range.StartCharacterIndex * 19349663 ^
            range.EndCharacterIndex * 83492791);
        float t = Hash01(seed);
        return Mathf.Lerp(range.RandomSizeMinScale, range.RandomSizeMaxScale, t);
    }

    private static void ApplyCharacterTransform(
        TMP_TextInfo textInfo,
        TMP_CharacterInfo characterInfo,
        Vector3 offset,
        float scale)
    {
        int materialIndex = characterInfo.materialReferenceIndex;
        int vertexIndex = characterInfo.vertexIndex;

        if (materialIndex < 0 || materialIndex >= textInfo.meshInfo.Length)
            return;

        Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;
        if (vertices == null || vertexIndex < 0 || vertexIndex + 3 >= vertices.Length)
            return;

        Vector3 center = (vertices[vertexIndex] + vertices[vertexIndex + 2]) * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            int currentVertexIndex = vertexIndex + i;
            vertices[currentVertexIndex] =
                center +
                (vertices[currentVertexIndex] - center) * scale +
                offset;
        }
    }

    private static bool TryReadPauseTag(string text, int startIndex, out int consumed, out float seconds)
    {
        consumed = 0;
        seconds = 0f;

        if (startIndex < 0 ||
            startIndex + PauseTagPrefix.Length >= text.Length ||
            !string.Equals(
                text.Substring(startIndex, PauseTagPrefix.Length),
                PauseTagPrefix,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int closeIndex = text.IndexOf(']', startIndex + PauseTagPrefix.Length);
        if (closeIndex < 0)
            return false;

        string value = text.Substring(
            startIndex + PauseTagPrefix.Length,
            closeIndex - startIndex - PauseTagPrefix.Length);

        if (!float.TryParse(
                value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out seconds))
        {
            return false;
        }

        consumed = closeIndex - startIndex + 1;
        seconds = Mathf.Max(0f, seconds);
        return true;
    }

    private static bool TryReadEffectTag(
        string text,
        int startIndex,
        int visibleCharacterIndex,
        List<ActiveEffectTag> activeEffects,
        List<DialogueTextEffectRange> effects,
        DialogueTextAnimationProfileSO textAnimationProfile,
        out int consumed)
    {
        consumed = 0;

        if (startIndex < 0 || startIndex >= text.Length || text[startIndex] != '[')
            return false;

        int closeIndex = text.IndexOf(']', startIndex + 1);
        if (closeIndex < 0)
            return false;

        string tag = text.Substring(startIndex + 1, closeIndex - startIndex - 1).Trim();
        bool isClosingTag = tag.StartsWith("/", StringComparison.Ordinal);
        string effectExpression = isClosingTag ? tag.Substring(1).Trim() : tag;
        string effectName = ExtractEffectName(effectExpression);

        if (!TryParseEffectType(effectName, out DialogueTextEffectType effectType))
            return false;

        consumed = closeIndex - startIndex + 1;
        if (!isClosingTag)
        {
            ResolveRandomSizeRange(
                effectExpression,
                effectType,
                textAnimationProfile,
                out float minScale,
                out float maxScale);
            activeEffects.Add(new ActiveEffectTag(effectType, visibleCharacterIndex, minScale, maxScale));
            return true;
        }

        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ActiveEffectTag activeEffect = activeEffects[i];
            if (activeEffect.EffectType != effectType)
                continue;

            activeEffects.RemoveAt(i);
            if (visibleCharacterIndex > activeEffect.StartCharacterIndex)
            {
                effects.Add(new DialogueTextEffectRange(
                    activeEffect.StartCharacterIndex,
                    visibleCharacterIndex,
                    effectType,
                    activeEffect.RandomSizeMinScale,
                    activeEffect.RandomSizeMaxScale,
                    textAnimationProfile.RandomSize.ClampMinScale,
                    textAnimationProfile.RandomSize.ClampMaxScale));
            }

            return true;
        }

        return true;
    }

    private static bool TryParseEffectType(string value, out DialogueTextEffectType effectType)
    {
        effectType = DialogueTextEffectType.Tremble;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        switch (value.Trim().ToLowerInvariant())
        {
            case "shake":
                effectType = DialogueTextEffectType.Shake;
                return true;
            case "tremble":
            case "jitter":
                effectType = DialogueTextEffectType.Tremble;
                return true;
            case "punch":
            case "pop":
            case "emphasis":
                effectType = DialogueTextEffectType.Punch;
                return true;
            case "wave":
            case "wobble":
                effectType = DialogueTextEffectType.Wave;
                return true;
            case "float":
            case "drift":
                effectType = DialogueTextEffectType.Float;
                return true;
            case "rand_size":
            case "random_size":
            case "randomsize":
            case "size_jitter":
            case "sizejitter":
            case "drunk_size":
            case "drunksize":
                effectType = DialogueTextEffectType.RandomSize;
                return true;
            case "slowshake":
            case "slow_shake":
            case "drunkshake":
            case "drunk_shake":
                effectType = DialogueTextEffectType.SlowShake;
                return true;
            default:
                return false;
        }
    }

    private static string ExtractEffectName(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return string.Empty;

        int equalsIndex = expression.IndexOf('=');
        return equalsIndex >= 0
            ? expression.Substring(0, equalsIndex).Trim()
            : expression.Trim();
    }

    private static void ResolveRandomSizeRange(
        string expression,
        DialogueTextEffectType effectType,
        DialogueTextAnimationProfileSO textAnimationProfile,
        out float minScale,
        out float maxScale)
    {
        RandomSizeSettings settings = textAnimationProfile.RandomSize;
        minScale = settings.DefaultMinScale;
        maxScale = settings.DefaultMaxScale;

        if (effectType != DialogueTextEffectType.RandomSize ||
            string.IsNullOrWhiteSpace(expression))
        {
            return;
        }

        int equalsIndex = expression.IndexOf('=');
        if (equalsIndex < 0 || equalsIndex + 1 >= expression.Length)
            return;

        string value = expression.Substring(equalsIndex + 1);
        string[] parts = value.Split(',', ';', '|', '~');
        if (parts.Length < 2)
            return;

        if (!TryParseScale(parts[0], out float parsedMin) ||
            !TryParseScale(parts[1], out float parsedMax))
        {
            return;
        }

        settings.ResolveRange(parsedMin, parsedMax, out minScale, out maxScale);
    }

    private static bool TryParseScale(string value, out float scale)
    {
        scale = 1f;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string trimmed = value.Trim();
        if (trimmed.EndsWith("%", StringComparison.Ordinal))
            trimmed = trimmed.Substring(0, trimmed.Length - 1);

        if (!float.TryParse(
                trimmed,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out float parsed))
        {
            return false;
        }

        scale = parsed > 2f ? parsed / 100f : parsed;
        return scale > 0f;
    }

    private static bool TryCopyRichTextTag(
        string text,
        int startIndex,
        System.Text.StringBuilder displayBuilder,
        out int consumed)
    {
        consumed = 0;
        int closeIndex = text.IndexOf('>', startIndex + 1);
        if (closeIndex < 0)
            return false;

        consumed = closeIndex - startIndex + 1;
        displayBuilder.Append(text, startIndex, consumed);
        return true;
    }
}
