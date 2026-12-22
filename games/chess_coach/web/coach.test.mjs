import test from 'node:test';
import assert from 'node:assert/strict';
import {Chess} from 'chess.js';
import {CoachGame,LESSONS,describeMove,threats,pieceInfo} from './coach.mjs';

test('learner moves are legal and black never moves without a reply action',()=>{
 const model=new CoachGame();model.reset();assert.equal(model.view().legal.length,20);
 const initial=model.game.fen();assert.notEqual(model.move('e2','e5').error,'');assert.equal(model.game.fen(),initial);
 assert.equal(model.move('e2','e4').error,'');assert.equal(model.game.turn(),'b');assert.equal(model.game.history().length,1);
 assert.notEqual(model.move('d2','d4').error,'');model.undo();assert.equal(model.game.fen(),initial);
});
test('all original beginner lessons have valid positions and achievable goals',()=>{
 for(const lesson of LESSONS){
  const model=new CoachGame();model.reset('lesson',lesson.id);
  const move=Array.isArray(lesson.goal)?lesson.goal[0]:lesson.goal==='escape'?'d2e2':'f6g7';
  assert.equal(model.move(move.slice(0,2),move.slice(2,4)).error,'',lesson.id);
  assert.equal(model.done,true,lesson.id);assert.notEqual(model.feedback,'');
 }
});
test('a legal lesson alternative is not labelled an illegal chess move',()=>{
 const model=new CoachGame();model.reset('lesson','pawn');const before=model.game.fen();
 assert.equal(model.move('e2','e3').error,'');assert.match(model.feedback,/합법적인 수/);assert.equal(model.game.fen(),before);assert.equal(model.done,false);
});
test('castling, en passant, promotion and check rejection use chess.js rules',()=>{
 const model=new CoachGame();model.reset('lesson','castle');model.move('e1','g1');assert.equal(model.game.get('f1').type,'r');
 model.reset();model.game=new Chess('4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 2');model.move('e5','d6');assert.equal(model.game.get('d5'),undefined);
 model.reset();model.game=new Chess('4k3/P7/8/8/8/8/8/4K3 w - - 0 1');model.move('a7','a8','n');assert.equal(model.game.get('a8').type,'n');
 model.reset('lesson','check');assert.notEqual(model.move('d2','d3').error,'');
});
test('descriptions distinguish checkmate and recapture instead of inventing intent',()=>{
 const lesson=LESSONS.find(l=>l.id==='mate');assert.match(describeMove(new Chess(lesson.fen),'f6g7').detail,/체크메이트/);
 const game=new Chess('4k3/8/2p5/3p4/4P3/8/8/4K3 w - - 0 1');assert.match(describeMove(game,'e4d5').detail,/cxd5/);
 assert.ok(threats(game,'w').some(t=>t.square==='e4'));
});
test('restoring an invalid record leaves the current position unchanged',()=>{
 const model=new CoachGame();model.reset();model.move('e2','e4');const saved=model.snapshot();const fen=model.game.fen();
 assert.notEqual(model.restore({...saved,moves:['e2e5']}),'');assert.equal(model.game.fen(),fen);
 model.reset();assert.equal(model.restore(saved),'');assert.equal(model.game.fen(),fen);
});
test('stale analysis and stale opponent replies cannot mutate a new game',async()=>{
 let resolve;const engine={status:'준비됨',analyze:()=>new Promise(r=>{resolve=r;})};
 const model=new CoachGame(engine);model.reset();const pending=model.analyze();model.reset('lesson','pawn');resolve([{move:'e2e4',pv:['e2e4']}]);await pending;
 assert.equal(model.mode,'lesson');assert.deepEqual(model.candidates,[]);assert.equal(model.busy,false);
 model.reset();model.move('e2','e4');const reply=model.reply();model.reset();const initial=model.game.fen();resolve([{move:'e7e5',pv:['e7e5']}]);await reply;assert.equal(model.game.fen(),initial);
});
test('actual reply is validated and learner undo restores their decision point',async()=>{
 const model=new CoachGame({status:'준비됨',analyze:async()=>[{move:'e7e5',pv:['e7e5']}]});model.reset();const initial=model.game.fen();model.move('e2','e4');await model.reply();
 assert.equal(model.game.turn(),'w');assert.match(model.lastReply,/상대/);assert.equal(model.game.history().length,2);model.undo();assert.equal(model.game.fen(),initial);
});

test('a central pawn challenge explains the actual controlled central square',()=>{const game=new Chess();game.move('e4');assert.match(describeMove(game,'c7c5').detail,/중앙 d4/);});


test('piece inspection explains all six roles, restrictions and current legal moves',()=>{
 const game=new Chess();
 for(const square of ['a2','b1','c1','a1','d1','e1']){const info=pieceInfo(game,square);assert.ok(info.role&&info.can&&info.cannot&&info.special&&info.context);}
 assert.deepEqual(pieceInfo(game,'e2').moves,['e3','e4']);
 assert.match(pieceInfo(game,'e2').cannot,/정면/);
 assert.match(pieceInfo(game,'e7').context,/상대 말/);assert.deepEqual(pieceInfo(game,'e7').moves,[]);
 assert.equal(pieceInfo(game,'e4'),null);
 const pinned=new Chess('4r1k1/8/8/8/8/8/4R3/4K3 w - - 0 1');assert.ok(!pieceInfo(pinned,'e2').moves.includes('d2'));
 assert.match(pieceInfo(game,'b1').can,/L자/);
});
