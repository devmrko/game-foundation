import {readFileSync,writeFileSync} from 'node:fs';
import {CoachGame} from '../games/chess_coach/web/coach.mjs';
const model=new CoachGame({status:'준비됨'});const home=model.view();
model.reset('play','','looking-glass');const initial=model.view(),info=model.inspect('d2');
const record=process.argv.includes('--engine-record')?JSON.parse(readFileSync('build/chess-story-engine-match.json')):{pgn:'1. e4 e5 2. Qh5 Nc6 3. Bc4 Nf6 4. Qxf7# 1-0'};
model.game.loadPgn(record.pgn);const ended=model.view();model.undo();const undone=model.view();
writeFileSync('build/chess-story-states.json',JSON.stringify({home,initial,info,ended,undone}));
