# 여섯 하인 운영

[게임](https://casualaigame.online/)과 [www](https://www.casualaigame.online/)는 여섯 하인만 실행한다. Studio·다른 게임 선택·제작 API는 노출하지 않는다. 온라인은 같은 주소의 /race-rooms로 연결한다.

## 현재 구성

- `$OCI_TENANCY` / ap-chuncheon-1 / oke-shared-a1 / personal-services
- casualaigame Deployment: ARM64 단일 Pod, nginx와 Godot 컨테이너2개
- 요청 합계170m CPU·288Mi, 제한 합계1 CPU·640Mi
- 공개 VM158.180.86.241 nginx→워커 NodePort31082→Pod8080→정적 파일 또는 루프백8891
- NodePort는 기존 워커 내부 규칙 외에 VM10.55.0.190/32만 허용
- 기존 ocir-pull-yny 재사용, 새 IAM·LoadBalancer·PVC 없음
- 배포 이미지 digest·산출물 해시·실행 식별자는 로컬 `deploy/oke/release.json`에만 기록한다(저장소 제외, 아래 "계정 정보" 참고)

최초 배포는 CLI로 수행했고, 후속 재배포는 OCI Companion의 **배포 → 실행 이력·복구**에서 `casualaigame-companion` 파이프라인으로 실행했다. Companion의 기존 Deployment 가져오기는 단일 컨테이너만 지원하므로, 두 컨테이너 명세·파이프라인의 최초 준비는 CLI로 보완했다. `운영 서비스`의 빌드·재배포 등록과는 다른 경로이며 그 등록은 하지 않았다. kubeconfig/API 키·레지스트리 인증 파일은 소스에 포함하지 않는다.

## 계정 정보

클라우드 계정을 특정하는 값은 저장소에 두지 않고 환경 변수로 넘긴다. 실제 값과 배포 이력(`release.json`)은 배포하는 컴퓨터에만 둔다(`.gitignore`).

| 변수 | 뜻 |
|---|---|
| `OCI_TENANCY` | OCI 테넌시 이름 |
| `OCIR_REPO` | 이미지 저장소 경로 `<리전키>.ocir.io/<오브젝트 스토리지 네임스페이스>/oke/casualaigame` |
| `OKE_PIPELINE_ENV` | Companion 파이프라인이 쓰는 기존 클러스터 환경 이름 |
| `GAME_KUBECONFIG` | 배포용 kubeconfig 경로 |

## 재배포

기존 scripts/new-game.py로 servants 독립 프로젝트를 새 폴더에 생성한다. 그 프로젝트의 main.tscn을 사용해 Web을 내보내며 공통 실험실의 examples/kits/launcher를 배포하지 않는다. 내보내기는 Godot 오류 로그와 종료 코드를 함께 확인한다.

배포 소스는 검증 커밋의 별도 archive에서 준비해 동시 작업의 미커밋 변경을 섞지 않는다. Web preset의 include_filter에는 content/*.json과 필요한 자산 고지를 명시하고, 실제 내보낸 PCK를 --main-pack으로 시작해 콘텐츠 누락을 검사한다. 기존 사용자 제공 음악을 유지할 때는 권리가 확인된 해당 게임에 한해 --include-example-audio를 사용한다. 서버는 --script 진입점이므로 클라이언트 장면을 복사하지 않는 서버 컨텍스트에서는 project.godot의 run/main_scene 참조를 제거해야 한다. ARM 이미지 import에서도 SCRIPT ERROR/ERROR가 없어야 한다.

Containerfile의 컨텍스트는 web/(내보낸 파일), server/(project.godot·addons·scripts/serve-rooms.gd와 serve-race-rooms.gd), nginx.conf, godot.zip이다. 공식 Godot4.7.2 ARM64 ZIP의 SHA256은 Containerfile에서 검사한다. macOS에서 전송할 때 AppleDouble ._* 파일과 인증 파일을 컨텍스트에서 제외한다.

ARM VM에서 새 태그로 빌드·push한 후 workload.json의 IMAGE_DIGEST를 실제 `$OCIR_REPO@sha256:...`로 치환한 비공개 작업 파일을 만든다. 기존 Secret을 사용하고 다른 서비스의 Deployment를 바꾸지 않는다.

현재 검증한 배포본은 Companion에서 `배포 → 실행 이력·복구 → casualaigame-companion → 대상 확인 → 확인한 배포 실행`으로 적용한다. 실행 이력에서 OCI 성공뿐 아니라 실제 이미지 참조와 Pod 준비 상태도 확인한다. 개발 Mac의 Companion은 `/opt/homebrew/bin/kubectl`과 저장된 사설 API·SSH 터널 설정을 사용한다. 파이프라인은 기존 `$OKE_PIPELINE_ENV` 클러스터 환경을 재사용하지만 적용 대상은 `personal-services/casualaigame` Deployment 하나다. 식별자는 로컬 release.json의 companion 항목에 있다.

새 이미지 버전에는 두 컨테이너의 digest를 함께 갱신한 Kubernetes 명세를 새 배포 아티팩트로 준비하고 게임 파이프라인에 연결한 뒤 Companion에서 확인·실행한다. 현재 간편 등록 화면만으로 이 두 컨테이너의 빌드부터 배포까지 자동화되지는 않는다. 다음 명령은 Companion을 사용할 수 없을 때의 수동 복구 경로다.

```sh
kubectl --kubeconfig "$GAME_KUBECONFIG" apply -f rendered-workload.json -f deploy/oke/service.json
kubectl --kubeconfig "$GAME_KUBECONFIG" rollout status deployment/casualaigame -n personal-services
RACE_WS_URL=wss://casualaigame.online/race-rooms node scripts/check-race-protocol.mjs
```

GAME_KUBECONFIG는 유효한 API 키 프로필과 사설 API의 TLS 검증을 유지하는 배포용 설정이다. 현재 개발 Mac은 기존 관리 터널127.0.0.1:17443을 사용하며 기존 사용자 kubeconfig를 덮어쓰지 않았다. build/deploy의 설정·로그는 비공개 작업물이며 배포 파일이 아니다.

edge-http.conf는 최초 HTTP/인증용, edge-https.conf는 인증서 발급 후 적용본이다. VM의 /etc/nginx/conf.d/casualaigame.conf에 적용하고 nginx -t 성공 후 reload한다. 인증서는 기존 /opt/certbot/bin/certbot과 personal-certbot-renew.timer를 사용한다. DNS 두 이름은158.180.86.241을 가리켜야 한다.

## 확인과 복구

확인 항목은 Pod2/2 Ready, 두 도메인 HTTPS200, index.wasm의 application/wasm·gzip, Studio API404, 공개 WSS의 독립 테스트 클라이언트 경주다. 프로토콜 검사는 공유 방에 이미 다른 사람이 있으면 중단한다. 자동 검사를 실제 두 브라우저의 조작으로 바꿔 말하지 않는다.

잘못된 업데이트는 직전 고정 이미지로 workload를 다시 적용한다. 최초 버전에는 직전 배포가 없으므로 release.json의 검증한 digest를 사용한다. Recreate 전략이며 업데이트 중 접속이 잠시 중단된다.

방은 고정 코드oci의2인 손님 방이고 메모리 상태다. 서버 재시작·재배포 시 진행 경기는 종료된다. 복제본을 단순히2로 늘리면 방이 분리되므로, 공유 방 상태/라우팅을 해결하기 전에는1개를 유지한다. 실시간 CPU/메모리 Metrics API는 없어 요청량과 컨테이너 cgroup 관찰을 구분한다.

## 점검 페이지 준비

이미지 빌드 컨텍스트에 `maintenance/`를 추가합니다. 저장소 루트에서 다음 명령을 실행하고 출력 폴더를 컨텍스트에 복사하세요. 내보낸 Nginx include는 컨테이너 내부 `/opt/maintenance`를 참조합니다.

```sh
python3 addons/game_foundation/maintenance/maintenance.pyz export /absolute/context/maintenance --runtime-root /opt/maintenance --upstream http://127.0.0.1:8891 --service '게임' --lock addons/game_foundation/maintenance/maintenance.lock.json
```

Containerfile은 이 폴더를 이미지에 포함합니다. nginx.conf는 정적 게임 진입점·자산·readyz에 점검 guard를, race-rooms에는 JSON 503 복구를 적용합니다. 외부 edge-http.conf/edge-https.conf를 사용하는 호스트에도 같은 내용을 `/opt/maintenance`로 배치해야 합니다. 배포 전 `nginx -t`가 성공해야 하며, 외부 edge 파일 두 개를 동시에 include하지 않습니다. ACME 경로는 점검 대상에서 제외합니다.

계획 점검은 **외부 edge**의 maintenance.flag를 켜면 앱 전체를 교체하는 동안에도 안내가 유지됩니다. 읽을 수 있는 플래그 파일을 원자적으로 배치/제거하며 공개 웹 API를 열지 않습니다. 컨테이너 내부 플래그는 컨테이너 교체 시 사라지므로 외부 edge 플래그를 대체하지 않습니다. 컨테이너 USER 10001이 public 자산을 읽을 수 있게 디렉터리/파일 권한을 설정합니다. 기존 WebSocket 연결은 서버 graceful shutdown과 게임의 재접속 UI가 처리하며, 새 연결 실패는 JSON 503입니다.

로컬 검사는 `python3 scripts/check-maintenance-configs.py`입니다. 임시 경로에서 실제 컨테이너 Nginx의 정상→점검→복구·새 방 연결 실패를 검사하고 HTTP/TLS edge 설정을 구문 검사합니다. 실제 OKE/도메인/인증서 배포는 별도 운영 작업입니다.
