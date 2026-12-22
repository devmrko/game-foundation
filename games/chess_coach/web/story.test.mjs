import test from 'node:test';
import assert from 'node:assert/strict';
import {CoachGame} from './coach.mjs';
import {storyFor} from './story.mjs';
import {Chess} from 'chess.js';
const start=new Chess().fen();
function played(moves){const game=new Chess();for(const move of moves.split(' '))game.move(move);return {game,story:storyFor(game,start)};}
function theme(engine){const model=new CoachGame(engine);model.reset('play','','looking-glass');model.setAuto(false);return model;}

test('a full starting army has 32 named characters and Alice is the queen pawn',()=>{
 const model=theme();assert.equal(model.view().board.length,32);assert.equal(model.story().characters.length,32);
 assert.equal(model.inspect('d2').title,'앨리스 · 폰 · d2');assert.equal(model.inspect('h8').title,'사자 · 룩 · h8');
 assert.equal(model.story().outcome,null);assert.equal(model.story().log.length,1);
});
test('identities follow castling and en passant instead of being reassigned by square',()=>{
 let {story}=played('e4 e5 Nf3 Nc6 Bc4 Nf6 O-O');
 assert.equal(story.characters.find(c=>c.id==='w-e1').square,'g1');assert.equal(story.characters.find(c=>c.id==='w-h1').square,'f1');
 ({story}=played('e4 a6 e5 d5 exd6'));assert.equal(story.characters.find(c=>c.id==='w-e2').square,'d6');assert.equal(story.characters.find(c=>c.id==='b-d7').alive,false);
});
test('a captured Alice does not end the match and underpromotion preserves the original character',()=>{
 let {game,story}=played('d4 e5 c4 exd4');assert.equal(story.characters.find(c=>c.character==='alice').alive,false);assert.equal(game.isGameOver(),false);assert.ok(story.log.some(s=>s.id==='alice-exit'));
 ({game,story}=played('a4 h5 a5 h4 a6 h3 axb7 hxg2 bxa8=N'));const pawn=story.characters.find(c=>c.id==='w-a2');
 assert.equal(pawn.role,'n');assert.equal(pawn.name,'데이지');assert.equal(pawn.square,'a8');assert.equal(story.characters.find(c=>c.id==='b-a8').alive,false);
});
test('full matches reach real win, loss and repetition endings',async()=>{
 for(const spec of [
  {white:[['e2','e4'],['d1','h5'],['f1','c4'],['h5','f7']],black:['e7e5','b8c6','g8f6'],result:'win'},
  {white:[['f2','f3'],['g2','g4']],black:['e7e5','d8h4'],result:'loss'},
  {white:[['g1','f3'],['f3','g1'],['g1','f3'],['f3','g1']],black:['g8f6','f6g8','g8f6','f6g8'],result:'draw'}]){
  let calls=0;const model=theme({status:'준비됨',analyze:async()=>[{move:spec.black[calls++]}]});
  for(const [from,to] of spec.white){assert.equal(model.move(from,to).error,'');if(!model.game.isGameOver())await model.reply();}
  assert.equal(model.game.isGameOver(),true);assert.equal(model.story().outcome.result,spec.result);
  const saved=model.snapshot();const restored=theme();assert.equal(restored.restore(saved),'');assert.deepEqual(restored.story(),model.story());
  model.undo();assert.equal(model.game.isGameOver(),false);assert.equal(model.story().outcome,null);
 }
});
test('automatic replies happen once and reset cancels pending replies',async()=>{
 let calls=0;const model=new CoachGame({status:'준비됨',analyze:async()=>{calls++;return [{move:'e7e5'}];}});
 model.reset('play','','looking-glass');model.move('e2','e4');await new Promise(r=>setTimeout(r,520));
 assert.equal(calls,1);assert.equal(model.game.history().length,2);assert.equal(model.game.turn(),'w');
 model.reset('play','','looking-glass');model.move('e2','e4');model.reset();await new Promise(r=>setTimeout(r,520));
 assert.equal(calls,1);assert.equal(model.game.history().length,0);
});
