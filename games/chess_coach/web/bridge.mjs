import {CoachGame} from './coach.mjs';
import {StockfishEngine} from './engine.mjs';
const model=new CoachGame(new StockfishEngine());
let lastAttempt='',saveStatus='';
function save(){try{const raw=JSON.stringify(model.snapshot());localStorage.setItem('gf-chess-coach-v1',raw);lastAttempt=raw;saveStatus='이 브라우저에 저장됨';return '';}catch{saveStatus='저장 실패 · 저장 공간을 확인하세요';return '저장 공간을 사용할 수 없습니다.';}}
function view(){const state=model.view();if(state.theme&&state.mode==='play'&&!state.busy){const raw=JSON.stringify(model.snapshot());if(raw!==lastAttempt){lastAttempt=raw;save();}}return JSON.stringify({...state,saveStatus});}
window.chessBridge={
 inspect:square=>JSON.stringify(model.inspect(square)),
 view,
 dispatch:raw=>JSON.stringify(model.dispatch(JSON.parse(raw))),
 snapshot:()=>JSON.stringify(model.snapshot()),
 restore:raw=>model.restore(JSON.parse(raw)),
 save,
 load:()=>{try{const raw=localStorage.getItem('gf-chess-coach-v1');return raw?model.restore(JSON.parse(raw)):'저장한 대국이 없습니다.';}catch{return '저장 내용을 읽을 수 없습니다.';}}
};
