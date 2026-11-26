using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingEgoSwordVerticalStrike : AbilityLogic_DemonKingEgoSwordVerticalStrike
{
}

// 책임: 에고소드 세로 베기 패턴 실행을 검 액터에 위임하고 관련 대사를 재생한다.
public class AbilityLogic_DemonKingEgoSwordVerticalStrike : AbilityLogic_DemonKingBase
{
    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        EgoSwordActor sword = demon != null ? demon.EgoSword : null;
        if (sword == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingEgoSwordVerticalStrike);
        SpeakPatternAt(
            demon,
            BossSpeechSituationEnum.EgoSwordVerticalStrike,
            sword.ResolveSpeechAnchorPosition,
            sword.SpeechOffsetDelta);

        yield return sword.RunVerticalStrikeAbilityPattern(spec);
    }
}
