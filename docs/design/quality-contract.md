# 게임 제작의 재사용·품질 검사 설계

새 기능을 조립할 때 공통 구성과 필수 검증이 빠지는 문제를 줄인다. 2026-11-27 사용자 요청으로 네 Foundation에 같은 품질 원칙을 적용한다. 이 문서는 이 저장소의 구현 계약이며 개인 기억의 사본이 아니다. 전역 원칙은 지식 DB에서 관리하고 여기에는 기술별 실행 계약을 둔다.

## 적용 계약

| 원칙 | 이 저장소의 적용 |
|---|---|
| Q1 재사용 | 기존 엔진 기능과 공통 UI·입력·장르 키트 사용 |
| Q2 조합 | 타이틀·단계 화면·메뉴·플레이 흐름을 기존 공통 구성으로 조립 |
| Q3 상태 | 기존 준비·정지·연결 복구·결과·재도전·멀티터치 검사 유지 |
| Q4 자동 검사 | 기존 엔진 로그 검사와 UI/입력/도구 검사를 단일 명령에 연결 |
| Q5 독립 소비 | 생성 게임에 lock 해시 검증 도구를 포함하여 addon 현장 수정·누락 발견 |
| Q6 증거 | headless·실제 브라우저·실기기·시각 승인을 구분 |

## 구현과 경계

addons/game_foundation/verify_dependency.py는 foundation.lock.json에 고정된 파일의 해시를 표준 Python으로 검사한다. 누락·변조·프로젝트 밖 경로·빈 lock을 실패로 처리한다. 버전 업은 upstream 수정 후 의도적인 재설치로 처리하며 lock을 자동 재작성하지 않는다. 생성 게임은 같은 addon 도구를 실행하고 별도 구현을 복사하지 않는다.

기존 QUALITY_GATES.md의 장르별 계약을 유지한다. scripts/check-quality.sh는 기존 test.sh를 호출한다. 기존 test_tools의 패키지/생성 검사가 새 도구도 실제 소비하는지 확인한다. 새 UI·장르별 스타일 변경은 하지 않는다.

## 완료 기준

- `bash scripts/check-quality.sh`가 실제 검사를 실행하고 첫 실패에서 0이 아닌 코드로 종료한다.
- 새 검사는 정상 소비 예제와 의도적으로 잘못된 예제에서 각각 통과·실패를 검증한다.
- 기존 검사를 유지하며 진행 중인 다른 변경을 덮어쓰지 않는다.
- 실행한 검사·실행하지 않은 환경과 시각 확인을 분리해서 보고한다.

## 소비 프로젝트에서 실행

```sh
python3 addons/game_foundation/verify_dependency.py
```

고정 파일의 누락·변경을 찾는 검사다. lock과 검사 도구까지 동시에 악의적으로 고치는 행위를 인증하는 보안 서명은 아니다. 생성 게임은 별도로 Godot에서 실행하고 실제 입력·브라우저·휴대폰을 검증한다.

실제 실행 결과: [적용 검증](../reviews/quality-contract-validation.md).

## Studio와 개발 검사 보완 (2026-11-27)

Godot 검사와 별도로 Studio 서버의 Maven 테스트와 웹의 TypeScript·프로덕션 빌드를 CI에서 필수 작업으로 실행한다. 로컬은 scripts/check-studio.sh로 같은 검증을 실행한다. 검사 대상은 임시 디렉터리에 복사하여 기존 개발 서버·DB·웹 빌드에 영향을 주지 않고 형제 소스 없는 소비를 확인한다.

React Foundation은 커밋된 소스에서 빌드한 npm 패키지를 studio/vendor에 포함하고 package-lock.json으로 고정한다. 출처 커밋과 SHA-256을 studio/dependencies.lock.json에 기록한다. 개발 중인 형제 저장소 소스를 직접 참조하지 않는다. Spring Foundation은 기존 studio/foundation.lock.json의 바이너리 해시를 유지하며 이를 재현하는 소스 커밋을 dependencies.lock.json에 기록한다. CI와 로컬의 scripts/prepare-studio.sh는 그 커밋을 임시 체크아웃해 별도 Maven 저장소에 설치한다. 의존성을 검토 없이 최신 커밋으로 치환하지 않는다.

실행 도구는 Maven Wrapper를 저장소 안에 제공하고 FOUNDATION_REPOSITORY를 명시적으로 받는다. 폐기된 project-management 기본 경로와 형제 React 빌드 요구를 제거한다. 기존 Godot 검사는 유지하고 별도 Studio job 실패도 워크플로 실패로 처리한다.

Dependabot은 Studio Maven·npm과 GitHub Actions 업데이트를 매주 제안한다. Gitleaks는 전체 Git 이력을 비밀값을 가린 상태로 검사한다. 설정은 기본 브랜치 반영 후 실행되며 자동 병합은 구성하지 않는다.

## 외부 소비 경로 보강

외부 개발자용 시작·11개 장르 템플릿·안전한 자산 기본값·전체 소비 실행 검사 계약은 [재사용 점검 설계](0025-reuse-readiness.md)를 따른다. check-quality.sh는 임시 독립 프로젝트의 엔진 import/90프레임 실행도 검사한다. 이 검사는 실제 UI·실기기 검증과 구분한다.
