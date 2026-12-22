// Actual official WASM engine via UCI in Node. This is not a browser/UI test.
import {spawn} from 'node:child_process';
import {resolve} from 'node:path';
import {writeFileSync} from 'node:fs';
import {CoachGame} from '../games/chess_coach/web/coach.mjs';
import {StockfishEngine} from '../games/chess_coach/web/engine.mjs';
class UciProcess {
 constructor(){
  this.child=spawn(process.execPath,[resolve('games/chess_coach/node_modules/stockfish/bin/stockfish-19-lite-single.js')]);
  let buffer='';this.child.stdout.setEncoding('utf8');this.child.stdout.on('data',chunk=>{buffer+=chunk;const lines=buffer.split('\n');buffer=lines.pop();for(const line of lines)this.onmessage?.({data:line.trim()});});
  this.child.on('error',()=>this.onerror?.());this.child.stderr.on('data',()=>{});
 }
 postMessage(text){this.child.stdin.write(text+'\n');}
 terminate(){this.child.kill();}
}
const engine=new StockfishEngine(()=>new UciProcess());
try{
 await engine.ready;const model=new CoachGame(engine);model.reset('play','','looking-glass');model.setAuto(false);
 for(let ply=0;ply<260&&!model.game.isGameOver();ply++){
  if(model.game.turn()==='w'){
   const [{move}]=await engine.analyze(model.game.fen(),1,7);const result=model.move(move.slice(0,2),move.slice(2,4),move[4]||'q');if(result.error)throw Error(result.error);
  }else{await model.reply();if(model.analysisError)throw Error(model.analysisError);}
  if(ply%20===19)console.log('Actual engine plies:',ply+1);
 }
 const story=model.story();const result={engine:engine.status,plies:model.game.history().length,over:model.game.isGameOver(),outcome:story.outcome,storyScenes:story.log.map(s=>s.id),pgn:model.game.pgn()};
 writeFileSync('build/chess-story-engine-match.json',JSON.stringify(result,null,2));console.log(JSON.stringify({...result,pgn:undefined}));
 if(!result.over)throw Error('The bounded engine run did not reach an ending');
}finally{engine.worker.terminate();}
