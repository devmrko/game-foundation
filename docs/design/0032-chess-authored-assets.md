# 완성된 체스 모델을 가져와 사용하기

사용자가 제시한 완성된 3D 체스판의 형태에 맞추어 직접 조합한 기물을 외부 작가의 완성된 보드·기물·재질 세트로 교체한다. 규칙과 학습 UI는 유지한다. 자산 파일과 불러오기 어댑터는 게임이 소유하고 Foundation SDK에 체스 원화를 넣지 않는다.

## 조사와 선택 — 2026-11-27

- Poly Haven Chess Set — https://polyhaven.com/a/chess_set — Riley Queen의 대리석 보드와 흑백 표준 기물. 전체 약77K 삼각형, 흑백 기물이 독립 노드이고 재질·노멀·거칠기 텍스처를 제공한다. 공식 https://polyhaven.com/license 에서 CC0와 상업 사용·수정·재배포 허용을 확인했다. 이를 선택한다.
- Poly Pizza의 Chess Set/기물 — https://poly.pizza/search/chess — 더 단순한 저폴리곤 후보. 이번 사용자가 제시한 사실적인 보드/기물에 비해 단순하므로 선택하지 않는다.
- Sketchfab BenAissa_Karim Realistic Chess Set — https://sketchfab.com/3d-models/realistic-chess-set-full-board-with-pieces-4f5a651ec0c7405badbcf478ed1cab8f — 작가와 CC Attribution 표기가 있으나 약763K 삼각형으로 첫 웹 시제품에 더 무겁다. 선택하지 않는다.

검색 썸네일의 이미지를 기물로 쓰거나 출처 불명 미러에서 모델을 가져오지 않는다. 공식 Poly Haven API files/chess_set이 제공하는 1K glTF와 종속 파일을 내려받아 API의 MD5·크기를 비교하고 저장 파일의 SHA-256·원본 URL·제작자·선택 해상도·조회일을 source-lock.json에 기록한다. 원본 메시·텍스처 바이트는 유지하고 실행 시 좌표·단위·발 기준·방향만 맞춘다. 예시 렌더는 자산과 달리 사이트 저작물이므로 소스나 배포물에 복제하지 않는다.

## 연결과 검증

게임의 GFChessPiece3D를 모델 로더로 바꾼다. glTF의 기물별 원본 메시·PBR 재질을 재사용하고 원본 칸 간격을 게임의1칸에 균일 배율로 맞춘다. 보드도 같은 원본에서 가져와 기존 수제 판을 교체한다. 높이·바닥 경계·선택 범위는 원본 메시의 실제 AABB에서 계산한다. 이전 보기 전환·이동·포획·특수 수·설명 연결은 그대로 검사한다.

한 장면을 실제 게임 크기로 렌더링하여 여섯 기물·흑백 대비·판의 사선·모서리 잘림·이동 강조가 보이는지 먼저 확인한다. 그 뒤 전체 회귀 검사와 Web 빌드·자산 포함/고지 검사를 한다. 브라우저 관찰을 못 하면 GPU 렌더링으로 바꾸어 보고하지 않는다.
