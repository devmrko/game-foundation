# 별도 브랜치의 3D 기반 실험

2026-11-25 사용자가 2D 버전을 하나의 브랜치로 보존하고 다른 브랜치에서 3D도 구현하도록 요청했습니다. Git 저장소가 없던 디렉터리를 초기화하고 0.4.2 전체를 prototype/2d의 c5cddf6에 보존했습니다. 3D 작업은 prototype/3d에서 진행합니다.

목적은 기존 공통 기반을 사용해 실제 3D 사람형 캐릭터와 공을 움직여 보는 것입니다. 이번 예제는 3D 골 연습 한 가지이며 2D의 5개 장르를 모두 변환한 것으로 소개하지 않습니다.

먼저 확인한 원본 자료:
- Godot 첫 3D 게임: https://docs.godotengine.org/en/stable/getting_started/first_3d_game/index.html . CharacterBody3D·카메라·충돌·3D 위 UI라는 기본 구성을 따릅니다.
- KayKit Adventurers 공식 저장소: https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 , 고정 리비전 672074b73ba276876a19e8816ecdc5241817ab47. 원본 모델·애니메이션·텍스처와 CC0 고지를 포함합니다. 현재 itch의 2.0과 구분되는 1.0 자산입니다.
- 최신 제작자 소개: https://kaylousberg.itch.io/kaykit-adventurers . 공식 공개 자료의 사람형 비율·실루엣·기본 애니메이션을 먼저 적용하고 실제 카메라 화면에서 확인합니다.

공통 재사용: GFControls·GFGameInput·GFPreferences·GFPlayFlow·GFStorage를 그대로 사용합니다. GFActor3D는 CharacterBody3D와 원본 골격 AnimationPlayer를, GFSports3D는 RigidBody3D·접촉 시점·득점·시간을 담당합니다. GFWorkbench3D는 준비·플레이·일시정지·재시작과 소규모 콘텐츠 편집을 연결합니다. 2D의 GFWorld/GFActor에 3D 좌표를 억지로 넣거나 기존 저장 형식을 변경하지 않습니다.

입력은 WASD/방향키, J 행동, Esc 정지입니다. Space는 기존 원칙대로 게임 행동에 쓰지 않습니다. 고정 3인칭 대각 카메라로 이동·공·골문을 함께 보여 주고 마우스 잠금은 요구하지 않습니다. 모델 교체는 공통 리소스에서, 제목·플레이어 이름·속도·대사·경기 규칙은 예제 JSON에서 다룹니다.

검증: 이동·충돌·애니메이션·킥 접촉 시점·연타·정지·득점·콘텐츠 검증·실제 키 입력을 엔진에서 확인합니다. 장면 렌더링을 만들어 플레이어·안내자·공·골문·UI를 함께 검토합니다. 기존 2D 검사도 유지합니다. 2D 미리보기 8876은 유지하고 3D는 별도 웹 빌드와 8877 포트로 제공합니다. 브라우저 수동 확인 실패는 렌더링 확인과 구분합니다.
