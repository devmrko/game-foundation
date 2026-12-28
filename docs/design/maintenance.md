# 배포 중에도 접근 가능한 사용 불가 안내

앱이 내려간 동안에도 방문자에게 상태와 다음 행동을 안내하고 API에는 JSON 503을 유지한다. 2026-11-27 사용자 요청에 따라 [mobile-foundation 공통 계약 v0.3.0](https://github.com/devmrko/mobile-foundation/blob/v0.3.0/docs/design/maintenance.md)을 소비한다. 페이지와 프록시·클라이언트 로직은 이 저장소에서 다시 구현하지 않는다.

## 이 저장소의 적용

`addons/game_foundation/maintenance/maintenance.pyz`는 표준 Python만으로 실행하는 버전 고정 배포물이다. 같은 디렉터리의 maintenance.lock.json은 원본 저장소·버전·SHA-256을 기록한다. 검토 후 원본을 갱신하고 배포물을 교체하며 소비 앱에서 페이지 원본을 고치지 않는다. 애드온 ZIP과 열한 생성 템플릿에 도구를 전달한다. package-addon.py의 허용 확장자에 .pyz를 포함하며 dependency lock에 고정한다. scripts/check-consumers.py는 독립 생성 게임에서 export를 실행한다. OKE Containerfile은 별도 정적 maintenance 디렉터리를 복사하고 컨테이너와 HTTP/TLS edge 설정은 공통 include를 사용한다.

`scripts/check-quality.sh`는 기존 검사를 유지하고 이 배포물의 실제 Nginx 중단/복구 검사를 실행한다. 앱의 업무 오류와 인증은 가로채지 않고, 쓰기·WebSocket 요청을 자동 재시도하지 않는다. 점검 플래그는 외부 배포 계층에서만 전환한다. 실제 운영 서버와 외부 CDN/LB는 이 변경에서 수정하지 않는다. 설정·사용 절차는 [배포 안내](../maintenance.md)를 따른다.

## 검증 경계

실제 임시 백엔드와 Nginx로 정상→중단→복구·시간 초과·점검 on/off·API/HTML·POST 비재전송을 검사한다. 게임은 기존 컨테이너 설정의 실행과 HTTP/TLS edge 구문도 검사한다. 프록시/호스트/DNS 자체 장애는 별도 외부 계층이 필요하며, 새 기능이 실제 운영에 적용되었다고 보고하지 않는다.
