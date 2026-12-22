# Studio의 React Foundation 패키지

형제 저장소 없이 Studio 웹을 설치하기 위한 `@devmrko/react-foundation-core` 배포물입니다. 구현은 원본 React Foundation에서 관리합니다. 원본 저장소·커밋과 SHA-256은 [의존성 기록](../dependencies.lock.json)에 있습니다.

갱신할 때는 원본의 검토한 커밋을 별도 작업 디렉터리에 체크아웃하고 `npm ci --ignore-scripts`, core 빌드와 테스트를 실행한 뒤 `npm pack`으로 교체합니다. 패키지 해시·출처 커밋·웹 package-lock.json을 함께 갱신하고 `bash scripts/check-studio.sh`를 통과시킵니다. 작업 중인 형제 소스를 바로 묶거나 해시만 자동 재작성하지 않습니다.
