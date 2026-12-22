# 공통 품질 계약 적용 검증

2026-11-27, 현재 로컬 작업 트리에서 Codex가 실행한 원본 검증 기록이다. 기존 진행 중 변경은 보존했다. 원격 CI 실행·릴리스·소비 프로젝트 일괄 업그레이드는 수행하지 않았다.

- Godot 4.7.2에서 `bash scripts/check-quality.sh` 종료 0. 기존 엔진·2D/3D·키트·방·플레이 흐름·race/UI/메뉴/스크롤/멀티터치/균형 검사 실패 0.
- Python 도구 테스트 9개 통과. 새 검증은 생성 addon의 해시 정상/변경/누락과 잘못된 lock/경로를 검사했다.
- 별도 임시 디렉터리에 arcade 소비 게임을 생성해 Godot editor import와 headless 90프레임 실행을 확인했다. 생성 게임에 설치된 검증 도구도 종료 0.
- 기존 test_tools가 addon ZIP 재현성/포함 자원과 11개 생성 템플릿을 확인했다.
- 이번 작업은 화면 스타일 변경이 아니다. 실제 브라우저·실기기·새 시각 승인은 수행하지 않았다.

## Studio CI·의존성 보완 검증 (2026-11-27)

Codex가 이 작업 트리에서 추가 실행했다. 작업 중 반영된 별도 커밋 9c84950의 소비 안내·검증 변경은 보존했다. 원격 push와 새 GitHub CI 실행은 하지 않았다.

- `bash scripts/check-quality.sh` 종료 0. Godot 기존 상태·입력 검사, Python 도구 테스트 12개 및 11개 생성 템플릿의 독립 import/headless 90프레임 검증 통과. 90프레임은 기동 검사이며 전체 플레이 검증을 의미하지 않는다.
- `bash scripts/prepare-studio.sh` 종료 0. Spring Foundation 715796172a7ecdfe6fb531122c4464669a605194를 임시 체크아웃해 빌드한 JAR가 기존 두 SHA-256과 일치했다. 변경 중인 형제 저장소를 사용하지 않았다.
- React Foundation 75eaad95aab847e45d7ee39615c1fb86e7b77651의 커밋된 소스를 별도 디렉터리에서 npm ci/core 빌드/테스트 28개 통과 후 pack했다. 패키지와 출처·해시를 저장소에 포함하고 웹 lock을 갱신했다.
- `bash scripts/check-studio.sh` 종료 0. 임시 디렉터리에서 Studio Java 테스트 3개·Maven verify와 TypeScript·Vite 빌드를 통과했다. 개발 DB와 dist는 검사 대상으로 사용하지 않았다. 의존성 변조·누락 거부 테스트도 통과했다.
- Gitleaks 8.30.1의 전체 Git 이력·변경 파일 검사 탐지 0건, actionlint 1.7.12 검사 통과. 고정 의존성의 이후 업그레이드는 별도 검토가 필요하다.
- 기존 /api/fonts/korean의 런타임 경로 안내는 빌드 경고로 남았다. 새 브라우저·휴대폰·유료 생성 API 검증은 수행하지 않았다.

## 개발 방법론 전달 보강 검증 (2026-11-27)

CONSUMER_GUIDE/CREATION_GUIDE는 유지하고 addon의 DEVELOPMENT.md를 추가했다. 생성 AGENTS와 README에서 재사용 지도·작은 기능 변경·상태/실패 검사·완료 증거로 연결한다.

- 공유 작업 트리의 전체 검사에서는 별도로 수정 중인 race_view.gd/race_workbench.gd/servants.json 및 관련 UI 테스트가 있었으며, 네 캐릭터의 지연 시작 후 결승 도달 검사 4건이 실패했다. 이 작업에서는 해당 경주 구현·테스트를 수정하거나 되돌리지 않았다.
- 범위를 분리하기 위해 기준 커밋 9c84950을 임시 디렉터리에 풀고 이번 scripts/new-game.py와 addon DEVELOPMENT.md만 적용했다. `bash scripts/check-quality.sh` 종료 0: 기존 엔진/상태/입력 검사, Python 도구 테스트 10개, 11개 생성 게임의 독립 import와 90프레임 기동 통과. 패키지 ZIP에도 DEVELOPMENT.md가 포함됨을 확인했다. 원본 로그는 .tools/method-isolated-game.log에 생성했다.
- 이 결과는 이번 생성/안내 보강과 기준 커밋의 검증이다. 동시 수정 중인 공유 작업 트리 전체가 통과했다는 주장이 아니다. 실제 브라우저·실기기·시각 품질·유료 생성 API 검증, 원격 push/새 원격 CI는 수행하지 않았다.

## v0.7.0-alpha.2 release validation (2026-11-27)

- Tested committed gameplay fix 322f893 with this release: engine checks, 12 Python tests and independent startup of all 11 generated templates passed.
- prepare-studio.sh and check-studio.sh passed with the pinned Spring 0.2.0 Maven bundle. Studio Java tests, TypeScript and Vite build passed without a token for another private repository.
- The bundle includes core/starter JARs/POMs, parent POM, sources and Javadoc; example server JARs and caches are excluded.
- Browser/device, paid image APIs and actual Oracle were not tested in this release.
