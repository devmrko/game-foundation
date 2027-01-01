# 코드를 쓰는 사람을 위한 안내

공통 코드를 고치거나 새 기능을 만들 때 보는 문서입니다. 받기, 검사, 빌드, 공개하는 방법과 낱말 뜻은 [사용 설명서](manual.md)에 있습니다.

## 1. 공통 코드 고치기

게임 안의 `foundation/`을 바로 고치지 않습니다. 그곳은 그 게임이 받아 온 사본이라서, 고쳐도 다른 게임에 전해지지 않습니다. 원본인 game-foundation 저장소에서 고치고, 게임이 새 버전을 받게 합니다.

1. game-foundation에서 고치고 [검사](../README.md#검사)를 돌립니다. 통과하면 커밋하고 `git push`로 올립니다. 올리지 않으면 게임이 받아 갈 수 없습니다.
2. 게임 저장소에서 새 버전을 받습니다. `<커밋>`에는 1번에서 만든 커밋의 번호를 넣습니다.

   ```sh
   git -C foundation fetch && git -C foundation checkout <커밋>
   ```

3. Godot 게임은 `python foundation/scripts/install-sdk.py godot`을 다시 실행합니다. 하지 않으면 옛 코드가 남아 있습니다.
4. 그 게임의 규칙 검사, 화면 검사, 웹 빌드를 확인합니다.
5. 게임 저장소에 새 버전을 쓴다고 기록합니다.

   ```sh
   git add foundation && git commit -m "Update game-foundation" && git push
   ```

다른 게임도 새 버전을 쓰려면 2~5번을 따로 합니다.

## 2. 새로 만들기 전에 찾아볼 것

폴더 이름은 이 저장소를 기준으로 적었습니다.

| 필요한 것 | 이미 있는 것 |
|---|---|
| 친구 방의 규칙을 서버에 연결하기 | C# `IRoomGame`, JavaScript `createRoom`([방 서버 안내](../experiments/unity_core/server/README.md)) |
| 방 서버 실행 파일 | `RoomServer.Run(args, "/my-rooms", 5193, …)` 한 줄. 차례로 방 주소, 포트, 방을 만드는 함수입니다 |
| 브라우저에서 방에 들어가기 | `web/rooms/room-client.mjs` |
| 카드 게임의 친구 방: 사람, 끊김, 시간, 초대 | `web/rooms/`의 `table-room.mjs`(서버), `room-view.mjs`·`room-page.mjs`(화면). 게임은 카드와 베팅만 더합니다 |
| 게임에서 나가 게임 고르는 화면으로 가기 | Godot `GFWebPage.leave()`, Unity `WebGameNavigation.OpenSitePath` |
| 브라우저에 진행 저장 | `web/browser/saved.mjs` |
| 화면은 Godot, 규칙은 JavaScript로 만들기 | `GFWebKit`, `GFWebPage`([안내](../addons/game_foundation/web/README.md)) |
| 칸에 맞게 글자 크기 맞추기, 단추와 판 모양 | `GFTextFit`, `GFMobileTheme` |
| Godot 웹 빌드 | `scripts/godot_web.py` |
| Unity 웹 빌드와 웹 페이지 | `GameBuild.Web(new WebPage { … })`([안내](../experiments/unity_core/README.md#웹-빌드)) |
| Unity 화면 부품 | `Runtime/Unity`([목록](structure.md#4-unity-화면-부품)) |
| 카드 족보와 확률 | `rules/playing_cards`([안내](../rules/playing_cards/README.md)) |
| C# 검사의 통과와 실패 세기 | `experiments/unity_core/tests/Checks.cs` |

두 게임 이상이 쓰는 것만 공통에 넣습니다.

## 3. 코드 모양

- 한 줄에 한 가지 일, 한 파일에 한 가지 역할만 둡니다. 파일은 500줄 안쪽으로 둡니다.
- 설명글은 코드가 하는 일이 아니라 **왜 그렇게 했는지**를 적습니다.
- 커밋하기 전에 정렬합니다. 정렬은 띄어쓰기와 줄바꿈을 정한 모양으로 맞추는 일입니다. 아래 도구가 대신하고, 설정 파일은 저장소 맨 위에 있습니다.

| 언어 | 명령 |
|---|---|
| JavaScript | `npx prettier@3 --write <파일>` |
| GDScript(Godot의 언어) | `gdformat -l 130 <파일>` (`pip install gdtoolkit`으로 설치) |
| C# | `dotnet csharpier <파일>` (0.30.6 버전) |
