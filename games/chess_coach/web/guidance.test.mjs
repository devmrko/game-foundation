import test from 'node:test';
import assert from 'node:assert/strict';
import {Chess} from 'chess.js';
import {pieceAdvice,pieceInfo} from './coach.mjs';
function legal(game,advice){for(const option of advice.options){const clone=new Chess(game.fen());assert.doesNotThrow(()=>clone.move({from:option.from,to:option.to,promotion:option.promotion||undefined}));}}
test('opening advice names legal concrete choices and prefers central knight development',()=>{
 const game=new Chess();const pawn=pieceAdvice(game,'e2');legal(game,pawn);assert.ok(pawn.options.some(m=>m.to==='e4'));
 const knight=pieceAdvice(game,'g1');legal(game,knight);assert.equal(knight.options[0].to,'f3');assert.match(knight.summary,/중앙/);
});
test('a blocked bishop suggests a different legal piece instead of pretending it can move',()=>{
 const game=new Chess();const advice=pieceAdvice(game,'c1');assert.match(advice.summary,/이동할 수 없습니다/);assert.match(advice.summary,/다른 동료/);legal(game,advice);
 assert.ok(advice.options.length);assert.ok(advice.options.every(m=>m.from!=='c1'));assert.ok(advice.options.some(m=>m.from==='d2'));
});
test('check advice only offers check evasions and enemy inspection never offers an enemy move',()=>{
 const game=new Chess('4r1k1/8/8/8/8/8/8/4K2R w K - 0 1');const advice=pieceAdvice(game,'h1');assert.match(advice.summary,/체크/);legal(game,advice);
 for(const option of advice.options){const after=new Chess(game.fen());after.move({from:option.from,to:option.to});assert.equal(after.turn(),'b');assert.equal(after.isAttacked(after.findPiece({type:'k',color:'w'})[0],'b'),false);}
 assert.deepEqual(pieceAdvice(game,'e8').options,[]);
});
test('advice flags immediate recapture, waits on the other turn and stops after the game',()=>{
 const game=new Chess('4k3/8/2p5/3p4/4P3/8/8/4K3 w - - 0 1');const advice=pieceAdvice(game,'e4');legal(game,advice);assert.match(advice.options.find(o=>o.to==='d5').reason,/잡을 수/);
 const ep=new Chess('4k3/8/8/8/3p4/8/4P3/4K3 w - - 0 1');assert.match(pieceAdvice(ep,'e2').options.find(o=>o.to==='e4').reason,/잡을 수/);
 const start=new Chess();start.move('e4');assert.match(pieceInfo(start,'g1').advice.summary,/상대 차례/);assert.deepEqual(pieceAdvice(start,'g1').options,[]);
 const mate=new Chess('7k/8/5QK1/8/8/8/8/8 w - - 0 1');mate.move('Qg7#');assert.match(pieceAdvice(mate,'g7').summary,/끝났습니다/);
});
