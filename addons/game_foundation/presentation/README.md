# 획득·피격·능력 피드백

GFVisualFeedback.play(kind, point, caption, options)는 Godot 입자·문자·효과음을 함께 재생한다. 게임 규칙이나 효과의 지속시간은 호출자가 관리한다. sound_enabled와 effects_volume으로 소리를 제어한다.

options의 color·direction·spread·speed는 색과 입자 방향·속도다. intensity는0.5~2 범위의 입자 수·크기 배율이며 기본값은1이다. font_size는14~28, 기본18이다. 큰 연출이 필요한 게임은 intensity1.8/font_size22처럼 호출하고 다른 게임의 기본값을 바꾸지 않는다. 문자에는 실제 굵기가 지정된 한글 글꼴을 사용한다.

화면 흔들림은 camera가 연결되어 있고 shake_enabled일 때만 발생한다. 수치/색/아이콘 하나만으로 모든 상태를 전달하지 않으며, 멀티플레이에서는 승인된 view의 상태 전이에서 효과를 재생한다.

## BGM

GFMusicPlayer는 AudioStreamPlayer 기반의 공통 재생기입니다. configure(path, level)로 게임별 음원을 지정하고, 실제 버튼 조작에서 unlock()을 호출한 뒤 반복 재생합니다. set_enabled와 set_level로 음소거·음량을 분리하고 포커스 이탈 시 일시정지합니다. 음원과 이용권은 게임 콘텐츠에 두며 공통 음악 라이브러리로 배포하지 않습니다. GFPreferences의 선택적 music/music_volume을 사용할 수 있습니다.

효과음은 effects_volume과 gain_db로 제어합니다. 발소리는 이벤트 효과음보다8dB 작게 재생합니다.
