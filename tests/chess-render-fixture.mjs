import {writeFileSync,mkdirSync} from 'node:fs';
import {CoachGame,pieceInfo} from '../games/chess_coach/web/coach.mjs';
const game=new CoachGame();game.reset();mkdirSync('build',{recursive:true});
writeFileSync('build/chess-3d-state.json',JSON.stringify({state:game.view(),info:pieceInfo(game.game,'e2')}));
