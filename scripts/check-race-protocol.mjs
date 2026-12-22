// Real WebSocket clients; this is API verification, not browser UI evidence.
import assert from 'node:assert/strict';
function client(){
 const socket=new WebSocket(process.env.RACE_WS_URL || 'ws://127.0.0.1:8878/race-rooms');
 const messages=[];let latest;
 socket.addEventListener('message',e=>{const v=JSON.parse(e.data);messages.push(v);if(v.type==='state')latest=v;});
 return {socket,get latest(){return latest;},send(v){if(socket.readyState===WebSocket.OPEN)socket.send(JSON.stringify(v));},
 async open(){await new Promise((ok,bad)=>{const timer=setTimeout(()=>bad(Error('connect timeout')),5000);socket.addEventListener('open',()=>{clearTimeout(timer);ok();},{once:true});socket.addEventListener('error',()=>{clearTimeout(timer);bad(Error('connect failed'));},{once:true});});},
 async wait(fn,timeout=6000){const end=Date.now()+timeout;while(Date.now()<end){const i=messages.findIndex(fn);if(i>=0)return messages.splice(i,1)[0];await new Promise(r=>setTimeout(r,10));}throw Error('race response timeout');}};
}
const a=client(),b=client(),c=client();let interval;let as=0,bs=0,cs=0,activeB=b;
const input=(seq,skill=false,item=false)=>({type:'input',seq,x:1,y:0,skill,item});
try{
 await Promise.all([a.open(),b.open(),c.open()]);
 a.send({type:'create'});const aw=await a.wait(v=>v.type==='welcome');
 const initial=await a.wait(v=>v.type==='state');
 if(aw.seat!=='black'||Object.keys(initial.players).length!==1){a.send({type:'leave'});await a.wait(v=>v.type==='left');throw Error('Shared room already occupied; live-player test skipped');}
 b.send({type:'join',code:aw.code});const bw=await b.wait(v=>v.type==='welcome');
 a.send({type:'setup',command:{type:'select',kind:'listener'}});
 b.send({type:'setup',command:{type:'select',kind:'stout'}});
 await a.wait(v=>v.type==='state'&&v.players.black.character==='listener'&&v.players.white.character==='stout');
 a.send({type:'ready'});b.send({type:'ready'});
 await Promise.all([a.wait(v=>v.type==='state'&&v.phase==='playing'),b.wait(v=>v.type==='state'&&v.phase==='playing')]);
 assert.equal(b.latest.game.state.racers.black.item,undefined,'ordinary client must not receive enemy inventory');
 assert.equal(a.latest.game.state.racers.white.item,'','listener sees nearby rival inventory');
 assert.ok(a.latest.game.state.water_sources.length>0,'track includes actual drinking water');
 assert.ok(a.latest.game.state.water_sources.every(v=>typeof v.available==='boolean'&&!('taken' in v)),'water view exposes viewer availability without authority bookkeeping');
 interval=setInterval(()=>{
  a.send({type:'input',round:1,command:input(++as,as%120===0,as%80===0)});
  const nextB=activeB===b?++bs:++cs;
  activeB.send({type:'input',round:1,command:input(nextB,nextB%120===0,nextB%100===0)});
 },50);
 await a.wait(v=>v.type==='state'&&v.game.state.racers.black.x>380,10000);
 b.socket.close();
 const lost=await a.wait(v=>v.type==='state'&&v.players.white?.connected===false);
 await new Promise(r=>setTimeout(r,250));
 a.send({type:'sync'});const frozen=await a.wait(v=>v.type==='state'&&v.players.white?.connected===false&&v.sequence>lost.sequence);
 assert.equal(frozen.game.state.time,lost.game.state.time,'server clock freezes on disconnection');
 c.send({type:'resume',code:aw.code,token:bw.token});await c.wait(v=>v.type==='welcome');
 const restored=await c.wait(v=>v.type==='state'&&v.players.white?.connected);
 cs=restored.game.state.racers.white.last_seq;activeB=c;
 assert.equal(restored.you,'white');
 await a.wait(v=>v.type==='state'&&v.game.state.racers.white.water===true,10000);
 await a.wait(v=>v.type==='state'&&v.game.state.racers.white.active>0&&v.game.state.racers.white.water===false,10000);
 c.send({type:'chat',text:'경주 재접속 확인'});
 await a.wait(v=>v.type==='state'&&v.chat.some(e=>e.text==='경주 재접속 확인'));
 const done=await a.wait(v=>v.type==='state'&&v.phase==='finished',(restored.game.state.duration+10)*1000);
 await c.wait(v=>v.type==='state'&&v.phase==='finished',6000);
 assert.equal(c.latest.game.state.winner,done.game.state.winner,'winner must agree');
 assert.equal(c.latest.game.state.finish_reason,done.game.state.finish_reason,'result reason must agree');
 assert.equal(done.game.state.finish_reason,'finish','moving racers should cross finish before time limit');
 clearInterval(interval);
 a.send({type:'ready'});c.send({type:'ready'});
 const rematch=await a.wait(v=>v.type==='state'&&v.phase==='playing'&&v.round===2);
 assert.equal(rematch.game.state.time,0);
 assert.equal(rematch.game.state.racers.black.kind,'listener');
 c.send({type:'leave'});await c.wait(v=>v.type==='left');
 await a.wait(v=>v.type==='state'&&v.phase==='abandoned');
 a.send({type:'leave'});await a.wait(v=>v.type==='left');
 console.log('Race WebSocket: selection → ready → per-viewer secrets → movement → disconnect freeze → resume → drink water → jet → chat → result → fresh rematch → leave ACK passed.');
}finally{clearInterval(interval);for(const p of [a,b,c])p.socket.close();}
