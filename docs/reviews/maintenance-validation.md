# 점검 안내 적용 검증

2026-11-27 독립 release worktree에서 기존 원본 작업 파일을 보존하고 검증했다. 기존 Godot 엔진·상태·방·게임 메뉴·입력·스크롤 검사와 Python 도구 12개, 열한 독립 생성 게임의 import/90프레임·lock·점검 export, 공통 Nginx 실프로세스 중단/복구가 통과했다. 실제 컨테이너 Nginx의 정상→점검→복구·자산·readyz·방 연결 JSON 503과 HTTP/TLS edge 구문 검사도 통과했다. JSON의 선택적 charset 매개변수를 필수로 요구하던 초기 검사 기대를 바로잡고 해당 검사를 재실행했다. 엔진 소비 검사는 실제 플레이·실기기·멀티플레이 검증을 대신하지 않는다.

공통 도구는 mobile-foundation 0.3.0의 c80913ff04b8b6581ae6ae9db353c7fb041cf3de에서 만든 bundle 1.0.0을 그대로 소비하며 maintenance.lock.json에 SHA-256과 출처를 고정했다. 페이지·네트워크 도우미 소스는 이 저장소에 중복 구현하지 않았다. Python/Spring 생성 앱과 게임 애드온이 같은 파일을 전달한다.

로컬의 최초 Nginx 실행은 macOS 샌드박스 sysctl 제한으로 실패했고 허용된 환경에서 재실행했다. Git diff 공백 검사와 actionlint를 통과했다. Gitleaks 최종 Git 이력/원격 CI 결과는 해당 실행이 증거다. 실제 운영 서버·OKE·외부 CDN/LB·DNS는 변경하지 않았다. 공통 정적 페이지의 Chrome 기본 창/360×740 다크 모드 관찰은 mobile-foundation 검증 문서에 있으며 JS 도우미의 실제 브라우저 상호작용과 iOS/Android 실기기는 미실행이다.

공통 도구를 mobile-foundation 0.3.1 (33bc28d77bab658167739b0855015f66a66ede3e) / bundle 1.0.1로 갱신했다. GitHub macOS에서 관찰된 검사 서버 시작 대기 초과에 대해 DNS 없는 loopback fixture·30초 준비 기한·조기 종료 보고를 사용한다. 이전 배포 태그는 보존한다.
