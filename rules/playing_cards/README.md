# 트럼프 카드 규칙

화면과 엔진이 없는 JavaScript입니다. 브라우저, Node 서버, 검사에서 같은 파일을 씁니다. 라이브러리는 필요 없습니다.

| 파일 | 하는 일 |
|---|---|
| `cards.mjs` | 카드 52장, 섞기, 5~7장의 족보 점수와 한국어 이름, 조사(을/를) 고르기, 되풀이되는 무작위 |
| `odds.mjs` | 이길 가능성(모두 세기·어림), 나를 이기게 하는 남은 카드(아웃), 콜에 필요한 확률 |
| `ring.mjs` | 두 명 이상이 하는 노리밋 홀덤 한 판. 차례, 올리기 범위, 올인, 사이드 팟, 남는 칩 |

```js
import { cards, best, random } from './cards.mjs';
import { exact } from './odds.mjs';
import { Ring } from './ring.mjs';

best(cards('As Ah Kd Kh 7c 5d 2s')).label;              // A와 K 투페어
exact(cards('Ah Kh'), cards('Qs Qd'), cards('Jh 4h 2c')).win;
const hand = new Ring(random(1), { chips: [100, 100, 100], dealer: 0 });
hand.act('call');                                       // 문제가 있으면 이유를, 없으면 ''를 돌려줌
```

- 카드는 0~51입니다. `카드>>2`가 숫자(0은 2, 12는 A), `카드&3`이 무늬입니다. 점수는 클수록 높고 같으면 비깁니다.
- `Ring`의 `hole`과 `deck`에는 모두의 패가 있습니다. 서버에서 쓸 때는 **보는 사람에게 숨길 것을 빼고** 보냅니다.
- 사람이 아주 나가면 `leave(seat)`을 부릅니다. 자기 차례가 아니어도, 올인했어도 폴드한 것이 됩니다.
- `random(seed)`는 검사용입니다. 사람끼리 하는 방에서는 예측할 수 없는 난수를 넣습니다.
- 검사: `node --test rules/playing_cards/*.test.mjs`. 다섯 장 2,598,960가지의 족보 수를 알려진 값과 맞추고, 무작위 6,000판과, 사람이 아무 때나 나가는 4,000판에서 칩의 합계가 그대로인지 봅니다.

이것을 쓴 게임은 텍사스 홀덤입니다. 설명 방법은 [배우는 게임, 카드·보드게임을 만드는 방법](../../docs/learning-games.md)에 있습니다.
