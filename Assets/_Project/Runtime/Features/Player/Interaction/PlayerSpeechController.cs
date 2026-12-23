using UnityEngine;

/// <summary>
/// 책임 :
/// - PlayerSpeechData 상황 키를 플레이어 말풍선 출력으로 변환한다.
/// - 실제 말풍선 UI 구현은 ISpeechBubblePlayback 계약으로만 접근한다.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerSpeechController : MonoBehaviour
{
    [SerializeField] private MonoBehaviour speechBubble;
    [SerializeField] private PlayerSpeechData speechData;

    private void Awake()
    {
        ResolveSpeechBubble();
    }

    public void SetSpeechDependencies(MonoBehaviour bubble, PlayerSpeechData data)
    {
        if (bubble is ISpeechBubblePlayback)
            speechBubble = bubble;

        if (data != null)
            speechData = data;
    }

    public void SpeakSituation(PlayerSpeechSituationEnum situation, float duration = 2f)
    {
        ResolveSpeechBubble();

        ISpeechBubblePlayback bubblePlayback = speechBubble as ISpeechBubblePlayback;
        if (speechData == null || bubblePlayback == null)
        {
            CapstoneDiagnostics.EditorOnlyLog.LogWarning("[PlayerSpeechController] Missing SpeechData or speech bubble playback.", this);
            return;
        }

        SpeechBubbleLine line = speechData.SelectLine(situation);
        if (!string.IsNullOrEmpty(line.Text))
            bubblePlayback.Speak(line, duration, speechData.BubbleTheme);
    }

    /// <summary>Shows an authored one-off line using the player's existing bubble and theme.</summary>
    public void SpeakLine(SpeechBubbleLine line, float duration = 2f)
    {
        if (string.IsNullOrWhiteSpace(line.Text)) return;
        ResolveSpeechBubble();
        if (speechBubble is ISpeechBubblePlayback playback)
            playback.Speak(line, duration, speechData != null ? speechData.BubbleTheme : null);
    }

    private void ResolveSpeechBubble()
    {
        if (speechBubble is ISpeechBubblePlayback)
            return;

        speechBubble = ResolveSpeechBubbleBehaviour();
    }

    private MonoBehaviour ResolveSpeechBubbleBehaviour()
    {
        MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (behaviour is ISpeechBubblePlayback)
                return behaviour;
        }

        return null;
    }
}
