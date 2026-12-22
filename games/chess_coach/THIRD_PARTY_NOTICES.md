# 체스 학습 시제품의 구성요소

- Foundation 0.8.0-alpha.1: 자체 코드 MIT, 폰트·기타 자산은 설치 애드온의 개별 고지 유지. 게임의 foundation.json과 생성 프로젝트 foundation.lock.json으로 버전·SHA-256을 고정한다.
- chess.js 1.4.0, Jeff Hlywa 및 기여자: BSD-2-Clause. https://github.com/jhlywa/chess.js/tree/v1.4.0 . 원본 ESM을 수정 없이 사용한다. Web의 licenses/chess-js-LICENSE.txt에 원문 고지를 제공한다.
- Stockfish.js 19.0.1, Chess.com LLC/Nathan Rugg 및 Stockfish 기여자: GPL-3.0. lite single-thread JS/WASM을 수정 없이 별도 Web Worker에서 실행한다. 정확한 대응 소스와 빌드 설명: https://github.com/nmrugg/stockfish.js/tree/v19.0.1 . 소스 아카이브: https://github.com/nmrugg/stockfish.js/archive/refs/tags/v19.0.1.tar.gz . Web의 licenses/stockfish-GPL-3.0.txt에 GPL 원문을 제공한다. 엔진을 자체 MIT 코드로 재허가하지 않는다.
- 3D Chess Set: Riley Queen / Poly Haven, CC0-1.0. https://polyhaven.com/a/chess_set / https://polyhaven.com/license . 공식 1K glTF 모델·PBR 텍스처는 원본 그대로 보존한다. 실행 시 단위·발 기준·방향을 맞추며 보드만 회전하여 a1을 어두운 칸으로 맞춘다. 파일별 원본 URL·MD5·SHA-256은 art/polyhaven_chess/source-lock.json, CC0 원문은 같은 폴더의 CC0-1.0.txt에 있다. 모델 로더와 연결 코드는 저장소 MIT다.
- 2D Chessnut 기물, Alexis Luengas: Apache-2.0. 원본 SVG·LICENSE.txt·COPYRIGHT.txt를 수정하지 않았다. 고정 리비전·파일 해시는 art/sources.json에 있다.

외부 서비스의 화면 구성은 학습 흐름 참고용이다. Chess.com·Lichess·본장기의 수업 문장·고유 그림을 복사하지 않았다. 여섯 개 연습의 한국어 설명과 국면 연결은 이 프로젝트에서 작성했다. BGM과 생성 인물 원화는 이 시제품에 포함하지 않는다.

- 거울 나라의 대국: 루이스 캐럴의 공개영역 원작 인물표를 바탕으로 한 프로젝트의 새 한국어 각색. https://en.wikisource.org/wiki/Through_the_Looking-Glass,_and_What_Alice_Found_There . 현대 번역·영화판 디자인은 복제하지 않는다.
- 원작 삽화2점: John Tenniel(1820–1914), 1871. Commons에서 public domain / PD-old-100 표기를 확인한 원본 JPEG를 수정하지 않고 사용한다. art/looking_glass/sources.json에 원본 URL·제작자·해시·확인일을 보존한다.
- 일반 대국의 상대 말과 동화 모드의 붉은 편은 CC0 모델의 재질을 실행 시 복제해 흰색 대리석 텍스처에 청회색 또는 붉은 틴트를 적용한다. 원본 파일의 해시는 유지하며 인물형 3D 모델로 바뀐 것으로 표시하지 않는다.
