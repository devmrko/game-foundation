# Suno·ElevenLabs Music으로 게임 음악 만들기

자연어로 음악을 만든 뒤 내려받은 파일을 게임 자산으로 연결할 수 있습니다. 경주뿐 아니라 액션·퍼즐·보드·스포츠·이야기 게임에도 같은 제작 절차를 적용합니다. 현재 Foundation에는 두 서비스의 자동 생성 API 연결이 없으며, 서비스 웹에서 생성→다운로드→게임에 적용하는 방식입니다.

## 서비스 선택과 사용 범위

공식 안내 확인일: 2026-11-27. 가격을 고정하지 않고 생성·배포 시점의 요금제와 약관을 다시 확인합니다.

|서비스|게임에 넣기 전 확인할 내용|
|---|---|
|[Suno](https://suno.com/)|공식 안내상 유료 구독 중 만든 음악에는 상업 이용 권한이 부여됩니다. 무료 생성곡은 개인·비상업용이며 나중에 구독해도 기본적으로 소급 허가되지 않습니다. [유료 권리](https://help.suno.com/en/articles/9601665)·[무료곡/소급 조건](https://help.suno.com/en/articles/2425729)|
|[ElevenLabs Music](https://elevenlabs.io/music)|공식 음악 약관은 Indie Game과 Studio Game을 구분합니다. 현행 표에서 일반 플랜은 Indie Game 용도를 허용하지만 Studio Game은 별도 권한이 필요합니다. Free는 다운로드가 허용되지 않는 등 파일 확보·API·표기 조건도 다릅니다. [음악 약관과 플랜별 권한 표](https://elevenlabs.io/music-terms)의 게임 정의·매출 기준·가입 자격까지 확인하세요.|

게임 안에서 음악을 사용하는 권한과 다른 개발자에게 음악 파일을 재사용하도록 배포하는 권한은 다릅니다. 특히 ElevenLabs 약관은 별도 서면 허가 없는 음악 라이브러리 제작·배포를 제한합니다. Foundation의 MIT를 생성 음악에 일괄 적용하거나 공통 무료 음원 묶음으로 제공하지 않습니다. 기존 사용자가 제공한 예제 음원의 이용권은 따로 확인해야 합니다.

## 짧은 샘플부터 만들기

먼저 장르·사용 화면·분위기·악기·빠르기·길이·보컬 유무를 정합니다. 대기실·플레이·결과를 한 곡으로 해결할지 별도로 만들지도 정합니다. 작가·가수·곡 이름을 복제 지시로 쓰지 말고 음악적 특징을 설명하세요.

예시 프롬프트:

```text
Instrumental background music for a whimsical fairy-tale casual game.
Light woodwinds, pizzicato strings, soft percussion, 112 BPM.
Playful and clear, without vocals or sudden loud hits.
Create a 60-second loop with a compatible beginning and ending.
Leave room for short pickup and ability sound effects.
```

액션은 긴장과 반응 속도, 보드는 오래 들어도 피곤하지 않은 밀도, 이야기는 대사를 가리지 않는 편성을 기준으로 바꿉니다. 생성 결과가 실제로 무봉제 루프라는 보장은 없으므로 반복 경계와 실제 플레이를 들어 보고 선택합니다.

## 게임에 적용하기

1. 허용된 다운로드 파일과 함께 서비스·모델·생성일·당시 플랜·곡 ID·이용 조건 링크를 게임의 자산 고지에 기록합니다. 결제 증빙·계정 정보는 비공개로 보관합니다.
2. 원본은 별도 보관하고 배포용 파일을 게임 소유 `content/audio/`에 놓습니다. 필요하면 Ogg Vorbis로 변환합니다. 변환은 사용 권리를 바꾸지 않습니다.
3. `servants` 템플릿은 `content/game.json`의 다음 설정으로 연결합니다. 다른 템플릿에는 이 키가 자동 적용되지 않습니다. 공통 `GFMusicPlayer`를 게임 장면에 연결하고 화면 흐름에 맞춰 재생을 제어하세요.

```json
"music": { "stream": "res://content/audio/theme.ogg" }
```

4. 작은 볼륨으로 실제 효과음과 함께 듣고 음악/효과음 볼륨을 따로 조정합니다. 메뉴 진입·게임 시작·정지·결과·재시도에서 중복 재생과 갑작스러운 끊김을 확인합니다. 루프 경계·클리핑·휴대폰 스피커도 확인합니다.
5. 웹은 사용자 조작 후 재생이 가능하도록 연결하고, 음소거·볼륨 저장·포커스 복귀를 확인합니다. 파일 import 성공만으로 브라우저에서 소리가 난다고 판단하지 않습니다.

관련 구현: `presentation/music_player.gd`의 GFMusicPlayer와 `preferences.gd`의 GFPreferences. 생성 서비스의 키를 JSON·클라이언트·공개 저장소에 넣지 않습니다. 이 안내는 수동 제작 절차이며 자동 생성·다운로드·라이선스 판정 기능이 아닙니다.
