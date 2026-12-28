# 비공개 저장소 권한에 의존하지 않는 Studio 배포 의존성

2026-11-27 릴리스 점검에서 game-foundation의 GITHUB_TOKEN으로 비공개 spring-foundation을 체크아웃할 수 없는 문제를 확인했다. 별도 PAT를 만들거나 복사하지 않는다. 검증한 Spring 0.2.0 Maven 배포 ZIP을 studio/vendor에 버전과 SHA-256으로 고정한다. prepare-studio.sh는 번들을 검증한 뒤 지정 Maven 저장소에 설치하고 기존 JAR 해시 검사를 실행한다. 출처 저장소·커밋은 dependencies.lock.json에 기록한다.

기존 React 배포물 고정, Godot 키트 상속/화면 조합을 유지한다. 새 공통 이름만 붙인 중복 wrapper를 추가하지 않는다. 원본 저장소 없이 고정 번들만으로 Studio Maven/웹 검증을 실행한다. v0.7.0-alpha.2는 기존 개발 알파 범위를 유지한다.
