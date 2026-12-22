# 외부 구성요소와 참고 자료

자체 코드·직접 작성 문서는 [MIT](LICENSE.txt)다. 아래 외부 자산·생성 소재·사용자 제공 음악의 조건은 각각 유지되며 이 코드 라이선스가 재허가하지 않는다.

## 실행 구성요소

- Godot Engine 4.7.2: [공식 소스와 MIT 라이선스](https://github.com/godotengine/godot/tree/4.7.2-stable), [Godot 라이선스·서드파티 고지](https://godotengine.org/license/). 엔진은 공식 릴리스 바이너리를 사용합니다. 엔진 소스 코드를 이 애드온에 복제하지 않았습니다.
- Noto Sans KR: [Google Fonts 원본](https://github.com/google/fonts/tree/main/ofl/notosanskr). `fonts/NotoSansKR.ttf`를 포함하며 SIL Open Font License 1.1은 [fonts/OFL.txt](fonts/OFL.txt)에 있습니다. 파일은 수정하지 않았습니다.
- Kenney Tiny Town 1.1: [공식 페이지](https://kenney.nl/assets/tiny-town), [사용 조건](https://kenney.nl/support). CC0-1.0. 원본 타일맵 PNG와 포함된 [라이선스](art/town/License.txt)를 배포합니다. 공식 다운로드가 403으로 실패하여 공개 미러의 ZIP을 취득했습니다.
- 0x72 / Robert의 DungeonTileset II 1.7: [제작자 페이지와 CC0 지정](https://0x72.itch.io/dungeontileset-ii). 원본 프레임·타일 PNG·README를 포함합니다. 라이선스 참조는 [art/dungeon/License.txt](art/dungeon/License.txt)에 있습니다. 제작자의 공식 확장 외에 별도 제3자 확장팩을 섞지 않았습니다.

그래픽의 미러 주소·고정 리비전·SHA-256은 [art/assets.lock.json](art/assets.lock.json)에 있습니다. DungeonTileset 폴더의 원본 파일 376개는 미러의 Git blob 해시와 일치함을 검사했습니다. 제작자 서버의 ZIP과 미러의 바이트 일치를 별도로 입증한 것은 아닙니다. 이미지 파일은 수정하지 않고 Godot 리소스로 조합합니다.

## 설계 참고

Godot의 노드·장면·신호, GDevelop의 행동·조건·동작·확장, PlayCanvas의 구성요소, Phaser의 장면 생명주기를 참고했습니다. 링크와 적용 경계는 원본 프로젝트의 `docs/design/0001-foundation/README.md`에 있습니다. 이들 예제의 구현 소스를 복사한 것은 아닙니다.

Ink·inkjs는 분기 시나리오 도구로 조사했지만 현재 의존성에 포함하지 않았습니다. 효과음은 공통 피드백 계층의 짧은 합성 파형입니다. 원본 저장소의 여섯 하인 예제에는 사용자 제공 음악이 별도로 있으나 공통 addon ZIP에는 포함하지 않습니다.

## 보관된 이전 LPC Revised 사람 캐릭터

LPC Revised, https://github.com/ElizaWy/LPC, revision f07f7f5892e67c932c68f70bb04472f2c64e46bc. OGA-BY 3.0. Stephen Challener (Redshrike), Eliza Wyatt (DeathsDarling), Durrani, Benjamin K. Smith (BenCreating). 선택한 의상·헤어·몸·머리의 원본 크레딧과 라이선스는 `art/lpc/`에 포함하며 화면의 ‘자산 출처’에서도 표시합니다. PNG는 수정하지 않고 Godot에서 레이어·프레임 선택·배율을 적용했습니다. 기존 CC0 자산과 다른 라이선스입니다.

## 생성 모험가·안내자 캐릭터

`art/hero/`의 모험가와 `art/guide/`의 안내자는 2026-11-25 imagegen으로 제작한 원화·걷기 시트입니다. 모험가는 사용자 확인 시안이며 안내자는 그 화풍의 파생 인물입니다. 생성 이력은 같은 폴더의 README.md·sources.json을 따릅니다. Sea of Stars·Eastward는 디자인 참고 링크이며 해당 게임의 이미지 파일을 배포하는 것이 아닙니다. 보관된 이전 LPC와 기존 CC0 자산의 고지는 계속 유지합니다.

## 3D 실험의 KayKit 캐릭터

Kay Lousberg의 KayKit Character Pack Adventurers 1.0, 공식 저장소 https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 , 리비전 672074b73ba276876a19e8816ecdc5241817ab47. CC0-1.0. Rogue.glb·Mage.glb에는 텍스처·골격·원본 애니메이션이 내장되어 있으며 파일을 변경하지 않았습니다. 게임에서 부착 무기를 숨기고 원본 대기·이동·비무장 킥을 선택합니다. 포함 파일의 출처·해시는 art/kaykit/sources.json, 원본 고지는 art/kaykit/LICENSE.txt에 있습니다. 현재 제작자 itch의 2.0 배포판을 가져온 것으로 표시하지 않습니다.

## mobile-foundation UI reference

Godot UI adapter tokens and screen layout patterns reference [mobile-foundation](https://gittea.cloud-handson.com/joungmin/mobile-foundation), revision `0de1baa3a16bbac418a7a061b4ab3deb3ac4177e` (MIT, Copyright 2026 devmrko). The pinned numeric/color subset and full MIT notice are in `ui/mobile_foundation/`. CSS/Jinja templates are reference sources; the game uses a Godot adapter.

## 분리된 예제 게임

여섯 하인의 그림·이야기·음악은 공통 패키지에 포함하지 않습니다. 원본 저장소 games/six_servants/THIRD_PARTY_NOTICES.md와 각 자산의 생성·출처 기록을 따릅니다.
