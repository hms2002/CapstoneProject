=== script_1 ===
# speaker: 1005 # face:Tutorial
마침내 문이 열렸군. 영겁과 같은 시간 동안 지루하던 참이었는데 말이지. # loc:dialogue.tutorialdarklordscript1.63a797f3e5
# speaker: 1005
여기까지 오다니 우선 칭찬해주지. # loc:dialogue.tutorialdarklordscript1.2aab7ea467

+ [네가 마왕인가. # loc:dialogue.tutorialdarklordscript1.725e918480]
    # speaker: 1005
    그렇다. 내가 마왕이다. 먼저 이곳에 왔던 그 용사를 찾으러 온 건가? 그녀는... 음... # loc:dialogue.tutorialdarklordscript1.demon_lord_reply
    -> script_1_after_first_choice

+ [먼저 온 나의 친우를 어떻게 했지? # loc:dialogue.tutorialdarklordscript1.7ca2bdf16d]
    # speaker: 1005
    친구. 용사를 말하는 건가. 이 얼마나 진부한 말인가... 그녀는... 음... # loc:dialogue.tutorialdarklordscript1.4afe771eb4
    -> script_1_after_first_choice

= script_1_after_first_choice
# speaker: ???
<color=purple>푸하하하하하하--!</color> # loc:dialogue.tutorialdarklordscript1.9e307f47fc

+ [...? # loc:dialogue.tutorialdarklordscript1.44c582df70]
    -> script_1_after_second_choice

+ [뭔가 기묘한 웃음 소리네. # loc:dialogue.tutorialdarklordscript1.6b2f3a167a]
    -> script_1_after_second_choice

= script_1_after_second_choice
# speaker: 1005
.... # loc:dialogue.tutorialdarklordscript1.79ef7f87b4
# speaker: 1005
(마왕은 스스로의 검을 질책하듯 주먹으로 가볍게 두드렸고, 검은 부르르 떨렸다.) # loc:dialogue.tutorialdarklordscript1.b5f533c56a
# speaker: 1005
크흠. 어쨌든. 너는 그녀를 찾기에는 너무 나약하다. # loc:dialogue.tutorialdarklordscript1.29a9b9f34b
# speaker: 1005
힘의 차이를 보여주지. # loc:dialogue.tutorialdarklordscript1.9c1b4eb321
-> END
