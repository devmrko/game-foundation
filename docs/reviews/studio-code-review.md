# Studio 최종 독립 코드 점검

2026-11-26 작업 트리를 직접 읽은 정적 검토다. 요청 범위는 추가 P0/P1, 기존 S1~S4 수정 누락, 방 authority·재접속·export·유료 생성 표시이다. 이 검토에서 테스트나 실제 생성 API를 실행하지 않았다. 부모 평가자가 전달한 테스트 성공을 독립 실행 결과로 인용하지 않는다.

**추가 P0/P1 및 기존 S1~S4의 수정 누락은 발견하지 못했다.** 이는 전반 완성·품질 점수·외부 API 호환을 보증하는 판정이 아니다.

## 기존 발견 재검토

| 항목 | 현재 소스에서 확인한 수정 |
| --- | --- |
| S1 프로젝트 저장 경로 공유 | `studio/web/src/App.tsx:1103`에서 kit URL에 project ID를 전달하고 `examples/kit_launcher.gd:55`–`:57`에서 save_namespace에 연결한다. `kits/gomoku_workbench.gd:18`, `three_d/workbench.gd:29`, `:257`에서 오목 진행·3D 설정·3D 진행을 각각 namespace로 분리한다. |
| S2 worker 종료 후 접수 불명 누락 | `App.tsx:933`–`:934`에서 recoveryRequired가 있고 결과 자산이 없으면 ‘원격 접수 결과 확인 필요·자동 재요청 안 함’을 표시한다. 서버는 GET에서 조회만 한다. |
| S3 디코딩 전 크기 검사 | `Assets.java:26`–`:35`에서 ImageReader로 지원 형식과 width/height를 검사한 뒤 read한다. PNG/JPEG 제한을 명시한다. |
| S4 생성 요청과 게시 결과 연결 | `Assets.java:47`에 requestId를 남기고 `GenerationWorker.java:21`–`:22`에서 전달한다. `StudioController.java:93`–`:95`가 generation.assetId 연결 전 장애로 남은 버전을 requestId로 찾아 RECOVERED로 반환한다. DB의 원래 작업 상태를 재작성하는 트랜잭션은 아니지만 유료 재생성 없이 결과를 회수할 경로가 추가됐다. |

## authority와 재접속 경계

- `network/room_service.gd:46`, `:55`–`:58`, `:88`에서 peer의 서버 보관 seat로 명령을 실행한다. 클라이언트가 player/seat를 보내 다른 색을 조작하는 경로는 없다. 기존 GFGameSession/GFGomokuKit를 실제 생성해 사용한다(`:10`).
- `:79`에서 round, `:85`–`:88`에서 revision을 검사한다. 재전송된 옛 경기 명령과 오래된 상태의 착수는 거절된다. phase가 finished로 바뀐 이후 추가 명령은 거절되므로 승리 횟수를 중복 반영하는 직접 경로도 보이지 않는다.
- 재접속 토큰은 Crypto의 24바이트 랜덤값이며(`:126`, `:153`–`:154`) 해당 peer의 welcome에만 전송한다(`:132`–`:133`). 일반 state에는 connected/ready만 포함한다(`:142`–`:148`). resume은 토큰과 기존 disconnected seat를 함께 검사한다(`:42`–`:49`). 공개 코드가 곧 재접속 권한은 아니다.
- 명시적 leave는 seat를 지우고 진행 중 경기를 abandoned로 바꾼 다음 left ACK를 보낸다(`:61`–`:66`). UI는 left를 받은 후에만 토큰 제거와 상위 화면 이동을 한다(`OnlineGomoku.tsx:93`–`:98`). 비정상 연결 종료는 seat를 보존하여 resume할 수 있다.
- 서버는 loopback 8890에 바인딩하고 연결/패킷 크기/처리 개수/방 개수·빈방 유효기간에 제한이 있다. 게스트·로컬 시연 경계이며 공개 인터넷 서비스의 계정·rate limit·영속 경기 기록·TLS 보안이 갖춰졌다는 판정은 아니다. 서버 재시작 시 방 종료는 UI에 명시돼 있다(`OnlineGomoku.tsx:317`–`:319`).

## export 경계

`ProjectExport.java:20`에서 기존 생성기를 실제 인자 배열로 호출한다. 사용자 이름을 shell 명령으로 이어 붙이지 않는다. `:27`–`:34`에서 고정 asset ID의 실제 PNG·provenance·Studio manifest를 포함하고, `:35`에서 생성 프로젝트의 main.gd를 GFStudioRuntime으로 바꾼다. `:38`–`:41`은 생성 디렉터리 아래 일반 파일을 ZIP에 넣는다. 공급자 키를 environment에서 읽는 서버 코드가 소비 프로젝트에 복사되는 경로는 보이지 않는다.

`StudioController.java:123`의 ZIP 파일명 패턴과 `ProjectExport.java:18`의 서버 생성 UUID 경로 때문에 다운로드 요청의 임의 경로 traversal은 허용하지 않는다. 2D 이야기만 export 가능하다는 제한도 검사한다(`ProjectExport.java:17`).

이전의 ‘export 생산 경로 없음’은 현재 소스로 해소됐다. 이 검토는 ZIP 압축 해제·해시 비교·독립 consumer 실행을 직접 재검증하지 않았으므로, 실제 실행 근거는 별도 QA 결과를 참조해야 한다.

## 추가로 발견한 작은 P2

**방 참가 전의 방 나가기 버튼이 동작하지 않는다.** `OnlineGomoku.tsx:143`은 room 유무와 관계없이 exit를 호출하고, `:117`–`:123`의 exit는 항상 leave 패킷을 보낸다. `GFRoomService.receive`는 미참가 peer를 `room_service.gd:52`–`:54`에서 ‘먼저 방에 참가’ 오류로 거절한다. 따라서 온라인 입장 화면에서 방을 아직 만들지 않고 ‘방 나가기’를 누르면 상위 모드 선택 화면으로 돌아가지 못한다. `room == null`이면 로컬 leave 콜백으로 복귀하고, 실제 방에 참가했을 때만 ACK를 기다리면 된다. 서버에 자리가 남는 기존 ACK 문제와는 구분한다.

## 생성 기능에 관한 최종 표현

키가 없으면 생성 버튼이 disabled이고 미연결을 표시한다(`App.tsx:817`–`:831`). 3D/이야기 생성은 capabilities에서 false다. 실제 청구액 미연동과 요청 횟수 제한도 명시한다(`App.tsx:900`–`:903`).

다만 image.connected는 여전히 서버 키 존재 여부를 뜻한다. 실제 계정·모델 사용 권한·서비스 응답·편집 multipart 호환의 확인을 뜻하지 않는다. 최종 결과는 **‘2D 생성/편집 어댑터 구현, 실제 호출 미검증’**으로 보고해야 한다. 가져온 PNG의 적용·export 검증과 실제 유료 생성 검증을 합산해 ‘전체 60점’ 또는 제작 목표 완료로 표현할 근거는 없다.
