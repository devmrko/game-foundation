import test from 'node:test';
import assert from 'node:assert/strict';

test('the browser bridge autosaves story progress, restores it and reports quota failures',async()=>{
 class WorkerStub {
  postMessage(text){
   const emit=data=>queueMicrotask(()=>this.onmessage?.({data}));
   if(text==='uci')emit('uciok');
   if(text==='isready')emit('readyok');
   if(text.startsWith('go ')){emit('info depth 5 multipv 1 score cp 0 pv e7e5');emit('bestmove e7e5');}
  }
  terminate(){}
 }
 const records=new Map();let quota=false;
 globalThis.Worker=WorkerStub;globalThis.window={};globalThis.localStorage={setItem:(k,v)=>{if(quota)throw Error('Quota');records.set(k,v);},getItem:k=>records.get(k)||null};
 await import('./bridge.mjs');await new Promise(r=>setImmediate(r));const bridge=window.chessBridge;
 const dispatch=command=>JSON.parse(bridge.dispatch(JSON.stringify(command)));
 dispatch({type:'start',mode:'play',theme:'looking-glass'});dispatch({type:'auto',enabled:false});
 assert.match(JSON.parse(bridge.view()).saveStatus,/저장됨/);
 dispatch({type:'move',from:'e2',to:'e4'});bridge.view();assert.deepEqual(JSON.parse(records.get('gf-chess-coach-v1')).moves,['e2e4']);
 dispatch({type:'reply'});await new Promise(r=>setImmediate(r));bridge.view();assert.equal(JSON.parse(records.get('gf-chess-coach-v1')).moves.length,2);
 dispatch({type:'home'});assert.equal(bridge.load(),'');assert.equal(JSON.parse(bridge.view()).story.characters.length,32);
 quota=true;dispatch({type:'move',from:'g1',to:'f3'});assert.match(JSON.parse(bridge.view()).saveStatus,/실패/);assert.equal(JSON.parse(records.get('gf-chess-coach-v1')).moves.length,2);
 quota=false;assert.equal(bridge.save(),'');assert.equal(JSON.parse(records.get('gf-chess-coach-v1')).moves.length,3);
});
