# 여섯 하인 단독 OKE 배포

casualaigame.online과 www.casualaigame.online은 여섯 하인 게임만 직접 실행한다. Studio·제작 API·다른 게임 선택 화면은 배포하지 않는다. 기존 생성기로 독립 소비 프로젝트를 만든 후 Web을 내보내고 서버는 같은 공통 애드온/경주 키트를 사용한다.

대상은 `$OCI_TENANCY`/ap-chuncheon-1의 oke-shared-a1, personal-services다. 기존 워커2대와 공개 진입 VM158.180.86.241을 재사용한다. 단일 Pod의 nginx8080과 루프백 경주 서버8891을 같은 ARM64 이미지의 두 컨테이너로 실행한다. 요청은 합계170m CPU/288Mi, 복제본1로 시작한다. 방 상태는 메모리이며 재시작하면 종료된다. 복제본 증설은 방 상태 분리/라우팅을 해결한 뒤 한다.

도메인→VM nginx TLS→기존 워커 NodePort31082→Pod nginx→정적 게임 또는 /race-rooms WebSocket 경로다. 새 포트는 VM 사설10.55.0.190/32만 허용한다. 기존 서비스·인증 설정·IAM은 변경하지 않는다. 게임 서비스는 새 이름으로 만들고 이미지 digest를 고정한다. 기존 인증 Secret ocir-pull-yny를 재사용한다.

실측: 두 노드 Ready, NodePort31080/31081/31083 사용 중,31082 미사용이다. Metrics API가 없어 실시간 CPU/메모리 사용률은 확인하지 못했다. 현재 Deployment 요청은 Knowledge100m/128Mi×2, Finance100m/128Mi×1, Sustena150m/512Mi×2다. 원본 kubeconfig의 세션은 만료되어 build/deploy 전용 복사본에 기존 API 키 프로필을 적용했다. 기존 kubeconfig는 수정하지 않는다.

검증은 공식 Godot ARM 바이너리 digest·소비 프로젝트 실행·이미지 ARM 아키텍처·Pod 준비 상태·도메인 HTTP/TLS·정적 파일·WebSocket 두 클라이언트 준비/상태/퇴장이다. DNS는 사용자가 두 이름의 A 설정을 완료했다고 알렸으며 공개 해석과 인증서 발급은 따로 확인한다. 배포 실패 시 새 Deployment/Service의 직전 이미지로 복구하고 공유 서비스를 재시작하지 않는다.
