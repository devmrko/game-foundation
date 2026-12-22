# 3D 골 연습 연결하기

사람형 캐릭터·공·경기장을 공통 애드온에서 불러오고 JSON의 이름·대사·규칙을 바꾸어 작은 3D 게임을 실행할 수 있습니다. 현재는 골 연습 한 장르의 실험입니다.

GFWorkbench3D를 상속하고 content_path에 프로젝트의 JSON 경로를 지정합니다. 원본 생성기의 sports3d 템플릿은 이를 연결한 독립 Godot 프로젝트를 만듭니다. 공통 로직을 게임마다 복제하지 않습니다.

JSON 필드: schema_version=1, dimension=3d, id·title·player_name·guide_name·guide_text, model=rogue 또는 mage, player_speed=1~10, duration=10~600, target_score=1~20의 정수, kick_strength=2~18입니다. GFContent3D에서 검사하고 GFStorage로 읽고 씁니다. 콘텐츠 편집은 로컬 저장하지만 경기 진행 저장은 아직 제공하지 않습니다.

## 다른 모델 연결

1. 재배포 가능한 GLB를 프로젝트에 넣고 원본 출처·라이선스를 보관합니다.
2. GFCharacterModel3D 리소스에서 scene, idle, run, kick 애니메이션 이름과 model_scale을 지정합니다.
3. kick_contact는 원본 애니메이션 초 단위의 접촉 시점입니다. animation_speed로 재생 속도를 조정해도 골격과 접촉은 같은 시간선을 사용합니다.
4. 새 모델 ID는 GFContent3D의 허용 목록과 편집기 선택지에 등록합니다.
5. 모델·방향·발/바닥·부착물·공 접촉을 실제 카메라 크기로 확인하고, 자동 검사와 장면 렌더링을 별도로 기록합니다.

기본 캐릭터는 KayKit Adventurers 1.0의 원본 GLB입니다. Idle·Running_A·Unarmed_Melee_Attack_Kick을 사용합니다. 원본 골격의 발 위치를 확인해 접촉을 0.35초로 잡았고 1.4배로 재생합니다. AnimationPlayer의 현재 샘플을 평가한 뒤 접촉을 발생시켜 큰 delta나 렌더링 샘플에서도 공과 자세가 일치하게 합니다. 실제 축구용 모션 캡처가 아니라 원본의 낮은 비무장 킥입니다.

이동은 CharacterBody3D, 공은 RigidBody3D입니다. GFControls·GFGameInput·GFPreferences·GFPlayFlow·GFStorage는 기존 2D와 공통으로 사용합니다. Space는 행동에 배정하지 않습니다. 전체/가까이 카메라는 같은 3D 장면을 보여 줍니다.

원본 모델·CC0 고지·리비전·해시는 ../art/kaykit/에 있습니다. 새로운 작업 전에는 ../CREATION_GUIDE.md를 확인합니다.
