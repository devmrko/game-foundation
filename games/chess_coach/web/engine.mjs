// Serial UCI requests: a stopped search must finish before the next is started.
export class StockfishEngine {
 constructor(workerFactory=()=>new Worker('./vendor/stockfish-19-lite-single.js')){
  this.status='불러오는 중';this.worker=workerFactory();this.queue=Promise.resolve();this.current=null;this.dead=false;
  this.ready=new Promise((resolve,reject)=>{this.resolveReady=resolve;this.rejectReady=reject;});
  this.ready.catch(()=>{});
  this.timer=setTimeout(()=>this.fail(Error('Engine startup timeout')),20000);
  this.worker.onmessage=e=>this.message(String(e.data));this.worker.onerror=()=>this.fail(Error('Worker failed'));
  this.worker.postMessage('uci');
 }
 message(line){
  if(line==='uciok'){this.worker.postMessage('setoption name Hash value 16');this.worker.postMessage('setoption name Skill Level value 0');this.worker.postMessage('isready');}
  if(line==='readyok'&&this.status!=='준비됨'){clearTimeout(this.timer);this.status='준비됨';this.resolveReady();}
  const row=line.match(/^info .*?depth (\d+).*?multipv (\d+).*?score (cp|mate) (-?\d+).*? pv (.+)$/);
  if(row&&this.current){const pv=row[5].trim().split(/\s+/);this.current.lines.set(Number(row[2]),{move:pv[0],pv,score:{kind:row[3],value:Number(row[4])},depth:Number(row[1])});}
  if(line.startsWith('bestmove ')&&this.current){const current=this.current;this.current=null;clearTimeout(current.timer);let lines=[...current.lines.entries()].sort((a,b)=>a[0]-b[0]).map(x=>x[1]);const best=line.split(' ')[1];if(!lines.length&&best!=='(none)')lines=[{move:best,pv:[best],score:null}];current.resolve(lines);}
 }
 fail(error){
  if(this.dead)return;this.dead=true;this.status='실패';clearTimeout(this.timer);this.rejectReady(error);
  if(this.current){clearTimeout(this.current.timer);this.current.reject(error);this.current=null;}this.worker.terminate();
 }
 analyze(fen,multi=3,depth=8){
  const task=this.queue.catch(()=>{}).then(async()=>{
   await this.ready;if(this.dead)throw Error('Engine unavailable');
   return new Promise((resolve,reject)=>{
    const timer=setTimeout(()=>this.fail(Error('Analysis timeout')),20000);this.current={resolve,reject,timer,lines:new Map()};
    this.worker.postMessage(`setoption name Skill Level value ${multi>1?20:0}`);this.worker.postMessage(`setoption name MultiPV value ${multi}`);this.worker.postMessage(`position fen ${fen}`);this.worker.postMessage(`go depth ${depth}`);
   });
  });this.queue=task;return task;
 }
}
