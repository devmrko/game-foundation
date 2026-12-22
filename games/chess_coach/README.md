# 한수씩 체스

초보자가 상대의 위협과 대응 후보를 확인하며 두는 Web용 체스 시제품입니다. 2D/3D 보기, 6개 짧은 기초 연습과 Stockfish 상대 대국, 요청형 후보 설명·위협 표시·되돌리기·브라우저 저장을 제공합니다. 설명은 규칙과 공격 관계에 근거한 한국어 문장입니다. 자유 대화형 AI 코치·개인별 진단·학습 효과 검증·온라인 대전은 포함하지 않습니다.

공통 Foundation의 키트/세션·테마·글꼴을 버전 고정 패키지로 참조합니다. 체스 규칙·학습 과제·브라우저 엔진 어댑터·기물 자산은 이 게임에 있습니다. Godot 네이티브에서는 체스가 실행되지 않으며 Web 빌드를 사용합니다.

## 이야기 한 판

홈에서 **거울 나라의 대국→흰 편으로 시작**을 선택합니다. 정상 시작 배치의32개 말 모두에 원작 인물을 배정하며, 모든 흰 말을 사용해 Stockfish의 붉은 편과 승패/무승부까지 둡니다. 앨리스 한 말만 조작하는 게임이나 짧은 퍼즐 모음이 아닙니다. 원작 수순을 강제하지 않고 실제 포획·체크·캐슬링·승격에 맞춰 각색한 이야기가 이어집니다.

기본은 자동 응수이며 ‘한 수씩 확인’을 켜면 상대 계속을 누르며 설명을 읽습니다. 말을 누르면 ‘앨리스 · 폰’처럼 인물과 현재 역할, 이동 규칙을 함께 확인합니다. 현재 장면과 지난 이야기 일지를 볼 수 있습니다. 되돌리기·저장 복원은 인물 위치와 이야기에도 적용됩니다. 진행은 브라우저에 자동 저장하고 저장 공간 문제를 표시합니다. 결과에서 되돌려 비교하거나 새 대국을 시작합니다.

3D는 Poly Haven의 표준 기물에 흰색/붉은색 재질과 인물 정보를 연결한 상태입니다. 원작 테니얼 삽화를 도입에 사용하며 개별 인물을 조각한3D 피규어 세트를 확보한 것으로 표시하지 않습니다. 현재 모드는 백 사용자와 로컬 엔진의 한 판이며 온라인 대전은 없습니다.

## 실행

저장소 루트에서 실행합니다. Godot4.7.2 Web export template, Python3.10+, Node/npm이 필요합니다. Foundation ZIP을 아직 받지 않았다면 빌더는 로그인된 gh로 비공개 릴리스에서 다운로드합니다. 직접 받은 ZIP은 --foundation-archive로 지정할 수 있으며 고정 해시를 검사합니다.

```sh
npm ci --prefix games/chess_coach
npm test --prefix games/chess_coach
python3 scripts/build-chess-coach.py
python3 -m http.server 8897 --bind 127.0.0.1 --directory build/chess-coach/web
```

브라우저에서 http://127.0.0.1:8897/ 을 엽니다. 기본은 입체 보드이며 보드 아래의 2D/3D 버튼으로 국면을 유지한 채 전환합니다. 기본 시점은 판의 모서리와 두께가 보이는 약간 사선인 구도이고, 위에서 보기로도 바꿀 수 있습니다. 기초 연습을 고르거나 설명 대국에서 흰색으로 둡니다. 상대는 '상대 계속'을 눌렀을 때 응수합니다. '후보 살펴보기'는 후보를 분석하고, 후보 선택은 이동 미리보기이며 '이 수를 직접 두기'로 실행합니다. 내 말이나 상대 말을 누르면 역할·가능한 이동/잡기·불가능한 행동·현재 합법 목적지를 읽습니다. 선택한 칸은 청록색 이중 테두리·밑동 링·이름표로 표시합니다. 설명 카드는 다음 행동·현재 국면·역할을 구분하고 이야기 소개와 가능/제한/특수 규칙은 펼쳐 봅니다. ‘지금 이렇게 검토해 보세요’의 최대 두 가지 합법 수는 이유와 경로를 미리 보여 주며 자동 착수하지 않습니다. 막힌 말은 다른 동료의 수를 명시해 제시합니다. 이 예시는 최선 수 판정이 아니며 ‘전체 국면의 후보 분석’은 Stockfish를 사용합니다. 상대 말은 관찰만 합니다. 말 승격은 퀸·룩·비숍·나이트를 고릅니다. 되돌리기는 학습자의 이전 결정 시점으로 돌아갑니다.

분석 탐색은 제한되어 있고 후보 간 장기적인 계획을 모두 설명하지 않습니다. 공격선 표시와 '이동 직후 잡히는가' 설명은 미래의 안전까지 보장하지 않습니다. 초기 학습 자료이므로 교육 전문가의 검토를 완료한 것으로 표시하지 않습니다.

구성·자산 조건은 THIRD_PARTY_NOTICES.md, 구현 선택과 참고 서비스는 docs/design/0030-finish-distance-and-chess-coach.md를 참고하세요.

## 플레이 화면

공식 Chess.com Coach/Focus Mode와 Ripstone Chess Ultra를 참고해 어두운 테이블 위의 보드를 중심에 두고 상대/내 차례를 위아래에 배치한다. 도움·이야기·기록은 한 번에 하나씩 연다. 인물 선택은 도움으로 들어가며 이야기 탭에서 전체 일지와 응수 속도 설정을 연다. 기록에는 실제 착수 전체가 순서대로 나온다. 이 구조는 시계·평점·온라인 상대 기능을 제공한다는 뜻이 아니다.

3D 입력은 실제 렌더 메시 표면을 Godot TriangleMesh로 판정한다. 작은 원본 메시를 판 단위로 변환한 BVH를 캐시하며 Control/SubViewport 좌표를 변환한다. 빈 곳을 누른 경우에만 판 바닥 칸을 사용한다. 다음 검사는 실제 GPU 렌더의 보이는 기물 내부 픽셀을 기준으로 머리·몸통·밑동을 검사한다. 실제 브라우저 입력 검사를 대신하지 않는다.

```sh
.tools/Godot.app/Contents/MacOS/Godot --path . --script tests/run_chess_pick_pixels.gd
```

## 3D 표현 확인

3D 기물과 판은 Riley Queen의 [Poly Haven Chess Set](https://polyhaven.com/a/chess_set), CC0 자산입니다. 원본 모델·1K 재질을 사용하며 코드로 직접 조합한 기물을 대체했습니다. 모델과 출처·해시·고지를 저장소에 포함하므로 실행 시 외부 다운로드는 없습니다. Godot의 SubViewport·Camera3D·Mesh·Tween으로 표시하고 공통 GFSceneBuilder3D는 테이블에 사용합니다. 3D는 같은 상태의 표현이며 Web 전용 규칙 실행 범위는 그대로입니다.

```sh
node tests/chess-render-fixture.mjs
.tools/Godot.app/Contents/MacOS/Godot --path . --script scripts/render-chess-coach.gd
```

실제 JS 초기 국면을 사용한 전체 화면 캡처가 build/chess-3d-390.png와 build/chess-3d-1200.png에 생성됩니다. 이는 네이티브 GPU 렌더링 확인이며 실제 브라우저 입력 검증을 대신하지 않습니다. 칸 선택·특수 수 표현·보기 전환·터치 드래그 검사는 루트의 bash scripts/test.sh에 포함합니다.

## 이야기 흐름 검사

저장소 루트에서 실행합니다. npm ci를 먼저 완료해야 하며 UI 검사는 로컬 Godot가 필요합니다.

```sh
npm test --prefix games/chess_coach
node tests/chess-story-fixture.mjs
bash scripts/godot.sh --headless --script res://tests/run_chess_story_ui.gd
node tests/chess-engine-match.mjs
node tests/chess-story-fixture.mjs --engine-record
.tools/Godot.app/Contents/MacOS/Godot --path . --script scripts/render-chess-story.gd
```

첫 UI 검사는 JS가 만든 실제 국면의 fixture로 도입·대국·결과·되돌리기·재도전의 Godot 포인터 경로를 확인합니다. 엔진 검사는 공식 Stockfish WASM을 Node UCI로 실행해 한 판을 끝내며 브라우저 검사가 아닙니다. render 명령은 엔진 기록으로 도입/진행/결말의390·1200 폭 화면을 캡처합니다.
