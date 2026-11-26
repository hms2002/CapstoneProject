using System;
using System.Collections;
using System.Collections.Generic;
using CapstoneAudio;
using UnityEngine;
using UnityGAS;

public sealed class AbilityLogicAsset_DemonKingEgoSwordCrossLaser : AbilityLogic_DemonKingEgoSwordCrossLaser
{
}

// 책임: 에고소드 십자 레이저 패턴 실행을 검 액터에 위임하고 발사 사운드를 전달한다.
public class AbilityLogic_DemonKingEgoSwordCrossLaser : AbilityLogic_DemonKingBase
{
    [SerializeField] private SoundRef laserFireSound;

    public override IEnumerator Activate(AbilitySystem system, AbilitySpec spec, GameObject initialTarget)
    {
        DemonKingController demon = GetDemonKing(system);
        EgoSwordActor sword = demon != null ? demon.EgoSword : null;
        if (sword == null)
            yield break;

        SpeakPattern(demon, BossSpeechSituationEnum.DemonKingEgoSwordCrossLaser);
        SpeakPatternAt(
            demon,
            BossSpeechSituationEnum.EgoSwordCrossLaser,
            sword.ResolveSpeechAnchorPosition,
            sword.SpeechOffsetDelta);

        yield return sword.RunCrossLaserAbilityPattern(spec, laserFireSound);
    }
}
