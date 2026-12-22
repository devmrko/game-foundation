# 외부 개발자의 독립 재사용과 시행착오 예방

2026-11-27 사용자 요청: 레이스를 여러 장르 중 하나로 다루고 다른 개발자가 가져다 쓸 수 있는지 점검한다. 기존 GFGameKit/GFGameSession·입력·화면·자산·저장·검증 구조를 재사용하며 장르 전체를 새로 구현하지 않는다.

## 완료 조건

- 음악 제작 경로는 Suno·ElevenLabs Music의 수동 생성/다운로드/게임 연결을 안내한다. API 자동 연결로 표시하지 않는다. 장르별 요구·이용 조건·자산 고지·루프/볼륨 확인을 생성 프로젝트에도 포함한다.

- README에서 별도 Studio/Java/React 저장소 없이 Godot 예제 생성·의존성 검사·실행 경로를 찾는다.
- 11개 템플릿의 실제 범위와 수정할 콘텐츠를 안내한다. RTS·체스·홀덤·국가 경영·완성형 농구는 미구현으로 구분한다.
- 캐릭터/물리/상태/턴/저장/서버 시야 등 공통 책임과 장르 책임을 구분하고, 기존 실패를 공통 구현과 실제 검사 파일에 연결한다. 자료로 확인한 외부 사례를 직접 플레이한 것으로 쓰지 않는다.
- 사용자가 승인한 자체 코드/직접 작성 문서는 MIT로 지정한다. 외부 자산·생성 자산·사용자 제공 BGM은 각각 기존 조건을 유지한다. 생성기는 예제 음악을 기본 배포하지 않고 --include-example-audio 명시 선택에만 복사한다. 실제 게임의 기존 BGM 설정은 바꾸지 않는다.
- 생성 게임에 CONSUMER_GUIDE.md·MIT 고지·수정 경계·자체 검증 명령을 포함한다. 설치 애드온의 추가 파일도 lock 검사에서 감지한다. Godot .import와 __pycache__는 생성 메타데이터로 제외한다.
- scripts/check-quality.sh는 기존 검사 후 임시 폴더에서11개 템플릿 각각을 생성하고 의존성 검사→Godot import→90프레임 실행→의존성 재검사를 수행한다. 엔진 종료0의 SCRIPT ERROR/ERROR도 실패한다. 캐시·원본 예제 폴더를 게임에 복사하지 않는다.
- 이 검사는 시작/리소스 독립성이다. 실제 입력·모바일·게임성·멀티 부하·자연어 생성 서비스를 검증했다는 뜻이 아니다.

## 발견한 경계

기존 README는 로컬 주소·개발 Studio를 앞에 두고 Godot 설치/첫 독립 실행을 설명하지 않았다. Studio는 로컬 React/Spring Foundation이 필요하다. 생성 경주는 라이선스 확인이 필요한 예제 음악을 자동 복사했다. 루트 자체 코드 LICENSE가 없었다. 의존성 검사는 기존 파일 변조/누락만 발견하고 새 애드온 파일 추가는 놓쳤다. 생성11개 검사는 참조/해시 검사이며 실제11개 엔진 실행은 아니었다.

기존2D 모듈은 GFSession, 새 키트는 GFGameSession을 사용한다. 두 API를 하나로 마이그레이션한 것으로 표시하지 않는다. 생성 소재 편집 템플릿과 자연어로 완성 게임을 만드는 제품을 구분한다. 신규 장르 규칙·키트 조합은 남은 구현이며 이번에 인터페이스 이름만 추가하지 않는다.

참조: Godot Project organization(https://docs.godotengine.org/en/stable/tutorials/best_practices/project_organization.html), InputEvent(https://docs.godotengine.org/en/stable/tutorials/inputs/inputevent.html), GitHub Licensing a repository(https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository), 기존 docs/references/web-game-flows.md. 조회2026-11-27. 장르별 추가 참조는 소비 안내 표에 둔다.
