// Information only. One of the three workout objects applies the chosen reward.
# speaker: 4102
# face: 4102: Normal
# anim: normal
너는 용사인가? 뭐냐, 그 빈약한 몸은! 그 몸으로 감히 마왕님께 덤비겠다고? 기합은 가상하다만, 단련이 한참 부족하군! # loc:dialogue.buffyeventdialogue.f5d6de8be6
마왕님을 때려눕히겠다고? 그 터무니없이 높은 목표는 마음에 드는군! 목표가 높을수록 몸도 더 높은 곳까지 올라가는 법이니까! # loc:dialogue.buffyeventdialogue.e91a89c18d
좋다! 이 버피가 직접 단련시켜 주마! 옆의 훈련 기구 셋 중 하나를 골라 당장 몸부터 움직여! 실시! # loc:dialogue.buffyeventdialogue.9b761efb02
-> END

=== training_complete ===
# speaker: 4102
# face: 4102: Normal
# anim: normal
허! 마지막 한 방은 제법이더군. 끝까지 해냈어! # loc:dialogue.buffyeventdialogue.training_complete.praise
그래, 실컷 몸을 써 보니 기분이 어떠냐? # loc:dialogue.buffyeventdialogue.training_complete.question

+ [힘들긴 한데… 한 번 더 해보고 싶어! # loc:dialogue.buffyeventdialogue.training_complete.eager_choice]
    # add_aff: 1
    하하! 숨이 턱까지 찼는데 벌써 다음 훈련을 찾는군! # loc:dialogue.buffyeventdialogue.training_complete.eager_reply
    좋아, 그 기합 마음에 든다! 다음엔 좀 더 센 걸 준비해 두마. # loc:dialogue.buffyeventdialogue.training_complete.eager_close
    -> END

+ [죽겠다… 잠깐만 숨 좀 돌릴래. # loc:dialogue.buffyeventdialogue.training_complete.tired_choice]
    허! 말할 숨은 아직 남았군. # loc:dialogue.buffyeventdialogue.training_complete.tired_reply
    그래, 오늘은 여기까지다. 숨 돌리고 나면 다리가 네 말을 듣는지도 확인해 봐라! # loc:dialogue.buffyeventdialogue.training_complete.tired_close
    -> END

=== training_intro ===
# speaker: 4102
# face: 4102: Normal
# anim: normal
가운데 저거 보이냐? 끝까지 힘껏 두들겨 패! # loc:dialogue.buffyeventdialogue.training_intro.instructions
-> END

=== training_first_intro ===
# speaker: 4102
# face: 4102: Normal
# anim: normal
너는 용사인가? 뭐냐, 그 빈약한 몸은! 그 몸으로 감히 마왕님께 덤비겠다고? # loc:dialogue.buffyeventdialogue.training_first_intro.greeting
그래도 그 터무니없이 높은 목표는 마음에 드는군! 목표가 높을수록 몸도 더 높은 곳까지 올라가는 법이니까! # loc:dialogue.buffyeventdialogue.training_first_intro.challenge
[camera cue] # feature: buffy_training_camera # presentation_only
가운데 저거 보이냐? 오늘 네 훈련 상대다. 힘껏 두들겨 패! # loc:dialogue.buffyeventdialogue.training_first_intro.target
금이 가도 멈추지 마라. 끝까지 박살 내는 거다! # loc:dialogue.buffyeventdialogue.training_first_intro.break
[camera cue] # feature: buffy_training_camera # presentation_only
자, 당장 몸부터 움직여. 실시! # loc:dialogue.buffyeventdialogue.training_first_intro.start
-> END

=== training_after ===
# speaker: 4102
# face: 4102: Normal
# anim: normal
하하! 오늘 훈련은 여기까지다! # loc:dialogue.buffyeventdialogue.training_after.done
근육도 쉬어야 더 강해지는 법이지! # loc:dialogue.buffyeventdialogue.training_after.rest
-> END
