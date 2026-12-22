import { Chess } from 'chess.js';
import {storyFor,STORY_CONTENT} from './story.mjs';

export const NAMES = {p:'폰',n:'나이트',b:'비숍',r:'룩',q:'퀸',k:'킹'};
export const LESSONS = [
 {id:'pawn',title:'폰의 첫 두 칸',topic:'기물 이동',fen:'4k3/8/8/8/8/8/4P3/4K3 w - - 0 1',goal:['e2e4'],prompt:'e2의 폰을 두 칸 전진해 보세요. 처음 움직이는 폰은 앞이 비어 있으면 두 칸 갈 수 있습니다.',hints:['폰은 앞으로 전진하고, 잡을 때는 대각선으로 갑니다.','e2의 폰을 선택해 e4로 옮겨 보세요.'],after:'처음 두 칸 이동으로 중앙 공간을 차지했습니다. 폰은 뒤로 돌아올 수 없다는 점도 기억하세요.'},
 {id:'capture',title:'지켜지지 않는 퀸',topic:'잡기',fen:'4k3/8/8/8/3q4/8/8/3RK3 w - - 0 1',goal:['d1d4'],prompt:'상대 퀸이 d4에 있습니다. 내 룩으로 잡을 수 있는지, 가는 길이 막혀 있는지 살펴보세요.',hints:['룩은 가로와 세로로 움직이며 다른 말을 뛰어넘지 못합니다.','d1에서 d4까지 비어 있습니다.'],after:'룩으로 상대 퀸을 잡았습니다. 이 국면에서는 남은 검은 킹이 d4의 룩을 바로 잡을 수 없습니다.'},
 {id:'check',title:'체크에 대응하기',topic:'킹 안전',fen:'4r1k1/8/8/8/8/8/3R4/4K3 w - - 0 1',goal:'escape',prompt:'검은 룩이 e파일에서 내 킹을 공격합니다. 킹을 피하거나 다른 말로 길을 막을 수 있을까요?',hints:['체크에는 킹 이동, 공격한 말 잡기, 공격선 막기를 검토합니다.','d2의 룩을 e2에 놓아 막거나 킹을 안전한 칸으로 피할 수 있습니다.'],after:'체크에서 벗어났습니다. 공격선을 막는 수와 킹을 움직이는 수는 모두 가능한 대응입니다.'},
 {id:'castle',title:'캐슬링으로 킹 옮기기',topic:'특수 수',fen:'4k3/8/8/8/8/8/8/4K2R w K - 0 1',goal:['e1g1'],prompt:'킹을 e1에서 g1으로 옮겨 짧은 캐슬링을 해 보세요. 룩은 자동으로 f1으로 이동합니다.',hints:['킹과 룩이 아직 움직이지 않았고 사이가 비어 있어야 합니다.','체크 중이거나 킹이 공격받는 칸을 지나가는 경우에는 캐슬링할 수 없습니다.'],after:'킹과 룩이 함께 움직였습니다. 실제 대국에서는 킹이 도착할 쪽이 더 안전한지도 살펴보세요.'},
 {id:'fork',title:'나이트의 양갈래 공격',topic:'전술',fen:'3r3k/8/8/4N3/8/8/8/4K3 w - - 0 1',goal:['e5f7'],prompt:'나이트로 킹과 룩을 동시에 공격해 보세요. 체크를 만들면 상대는 킹의 위협부터 해결해야 합니다.',hints:['나이트의 L자 이동을 확인하세요.','f7에서 h8의 킹과 d8의 룩을 함께 공격합니다.'],after:'f7의 나이트가 킹과 룩을 함께 공격합니다. 상대가 체크를 해소한 뒤 룩을 잡는 수를 검토할 수 있습니다.'},
 {id:'mate',title:'체크와 메이트의 차이',topic:'끝내기',fen:'7k/8/5QK1/8/8/8/8/8 w - - 0 1',goal:'mate',prompt:'한 수로 체크메이트를 만들어 보세요. 상대 킹의 도망갈 칸과 내 퀸을 잡을 수 있는지도 확인합니다.',hints:['체크만 만드는 것과 탈출까지 막는 것은 다릅니다.','Qg7을 검토해 보세요. g6의 킹이 퀸을 지킵니다.'],after:'체크를 피할 합법적인 수가 없어 메이트입니다. 킹을 실제로 잡아서 끝내는 게임은 아닙니다.'}
];
const uci = m => m.from+m.to+(m.promotion||'');
const clone = game => new Chess(game.fen());
const sideName = c => c==='w'?'흰':'검은';

export function threats(game, color=game.turn()) {
 const opponent=color==='w'?'b':'w';
 return game.board().flat().filter(p=>p&&p.color===color).flatMap(p=>{
  const attackers=game.attackers(p.square,opponent);
  return attackers.length?[{square:p.square,piece:p.type,attackers,text:`${p.square}의 ${NAMES[p.type]}: ${attackers.join(', ')}의 상대 말이 공격합니다.`}]:[];
 });
}

export function describeMove(game, moveText) {
 const after=clone(game);let move;
 try {move=after.move(moveText);}catch{return {move:moveText,title:'현재는 둘 수 없는 수',detail:'국면이 바뀌었습니다. 다시 분석하세요.'};}
 const facts=[];
 if(move.captured) facts.push(`${sideName(move.color==='w'?'b':'w')} ${NAMES[move.captured]}을 잡습니다. 잡은 뒤 다시 잡히는지도 확인하세요.`);
 if(move.isKingsideCastle()||move.isQueensideCastle())facts.push('킹과 룩을 함께 옮기는 캐슬링입니다.');
 if(move.promotion)facts.push(`폰을 ${NAMES[move.promotion]}으로 승격합니다.`);
 if(after.isCheckmate())facts.push('상대 킹이 체크를 피할 수 없어 체크메이트입니다.');
 else if(after.inCheck())facts.push('상대에게 체크를 걸어 킹의 위협에 대응하도록 합니다.');
 const controlled=[];
 for(const file of 'abcdefgh')for(let rank=1;rank<=8;rank++){const square=file+rank;if(after.attackers(square,move.color).includes(move.to))controlled.push(square);}
 const center=controlled.filter(s=>['d4','e4','d5','e5'].includes(s));
 if(center.length)facts.unshift(`${move.to}의 ${NAMES[move.piece]}이 중앙 ${center.join(', ')}에 공격선을 만듭니다.`);
 const targets=after.board().flat().filter(p=>p&&p.color!==move.color&&p.type!=='k'&&controlled.includes(p.square));
 if(targets.length)facts.unshift(`${targets.slice(0,2).map(p=>`${p.square}의 상대 ${NAMES[p.type]}`).join(', ')}에 공격선을 만듭니다.`);
 const recaptures=after.moves({verbose:true}).filter(m=>m.to===move.to&&m.isCapture());
 if(recaptures.length)facts.push(`상대가 ${[...new Set(recaptures.map(m=>m.san))].slice(0,3).join(', ')}로 이 말을 잡을 수 있습니다.`);
 else if(!after.isGameOver())facts.push('이 말을 바로 잡는 합법적인 응수는 없습니다.');
 if(!move.captured&&['n','b'].includes(move.piece)&&['1','8'].includes(move.from[1]))facts.unshift('뒷줄의 기물을 꺼내 전개하는 수입니다.');
 if(move.piece==='p'&&['d4','e4','d5','e5'].includes(move.to))facts.unshift('중앙 칸으로 폰을 전진시킵니다.');
 return {move:uci(move),from:move.from,to:move.to,san:move.san,title:`${NAMES[move.piece]} ${move.from} → ${move.to}`,detail:facts.join('\n')};
}

export const PIECE_GUIDES = {
 p:{role:'공간을 차지하고 길을 막는 말입니다. 끝줄에 도착하면 다른 말로 승격합니다.',can:'앞으로 한 칸. 시작 위치에서 아직 움직이지 않았다면 앞 두 칸이 비었을 때 두 칸도 가능합니다. 상대 말은 앞 대각선 한 칸에서 잡습니다.',cannot:'뒤로 가거나 옆으로 갈 수 없습니다. 정면의 말을 잡거나 다른 말을 뛰어넘을 수 없습니다.',special:'끝줄에서 퀸·룩·비숍·나이트 중 하나로 승격합니다. 상대 폰이 바로 직전 두 칸 전진했다면 조건에 따라 앙파상으로 잡을 수 있습니다.'},
 n:{role:'다른 말을 뛰어넘어 공격하고, 두 말을 동시에 노리는 데 쓰입니다.',can:'한 방향으로 두 칸, 직각 방향으로 한 칸인 L자로 이동합니다. 도착 칸의 상대 말을 잡습니다.',cannot:'가로나 대각선으로 곧게 갈 수 없습니다. 같은 편 말이 있는 칸에 도착할 수 없습니다.',special:'다른 말을 뛰어넘을 수 있는 유일한 기물입니다. 나이트의 체크는 중간을 막아 해결할 수 없습니다.'},
 b:{role:'대각선의 긴 공격선을 만드는 말입니다.',can:'대각선으로 원하는 만큼 이동하고, 처음 만나는 상대 말을 잡을 수 있습니다.',cannot:'가로·세로로 이동하거나 다른 말을 뛰어넘을 수 없습니다.',special:'처음 놓인 칸과 같은 색의 칸에만 갈 수 있습니다.'},
 r:{role:'열린 가로줄·세로줄을 장악하는 말입니다.',can:'가로·세로로 원하는 만큼 이동하고, 처음 만나는 상대 말을 잡을 수 있습니다.',cannot:'대각선으로 이동하거나 다른 말을 뛰어넘을 수 없습니다.',special:'조건이 맞으면 킹과 함께 캐슬링합니다. 룩만 움직이는 것이 아니라 킹을 두 칸 옮겨 실행합니다.'},
 q:{role:'가장 넓게 이동하며 여러 방향의 공격을 만드는 말입니다.',can:'가로·세로·대각선으로 원하는 만큼 이동하고 상대 말을 잡습니다.',cannot:'나이트처럼 뛰거나 다른 말을 뛰어넘을 수 없습니다.',special:'강한 말이지만 퀸을 잃어도 게임이 바로 끝나지는 않습니다. 보호 없이 공격받는 칸에 놓지 않도록 살펴보세요.'},
 k:{role:'반드시 지켜야 하는 말입니다. 체크를 피할 수 없으면 체크메이트로 패배합니다.',can:'주변 여덟 방향으로 한 칸 이동하고, 안전한 칸의 상대 말을 잡을 수 있습니다.',cannot:'상대가 공격하는 칸으로 가거나, 체크를 그대로 둔 채 다른 수를 둘 수 없습니다. 상대 킹 바로 옆에도 갈 수 없습니다.',special:'아직 움직이지 않은 킹·해당 룩, 빈 사이 칸, 체크 중이 아님, 킹의 통과·도착 칸이 공격받지 않음 등의 조건을 만족하면 캐슬링할 수 있습니다.'}
};
export function pieceAdvice(game,square){
 const piece=game.get(square);if(!piece)return null;
 if(game.isGameOver())return {summary:'대국이 끝났습니다. 되돌리기로 다른 선택을 비교하거나 새 대국을 시작하세요.',options:[]};
 if(piece.color==='b'){
  const targets=threats(game,'w').filter(t=>t.attackers.includes(square));
  return {summary:targets.length?`${square}의 상대 말은 ${targets.map(t=>t.square).join(', ')}에 공격선을 만듭니다. 내 말이 잡힐 수 있는지 보고 피하기·지키기·공격 말 잡기를 비교하세요.`:'상대 말입니다. 이동 방향을 살피고, 내 말을 그 공격선에 둘 때 보호할 수 있는지 확인하세요.',options:[]};
 }
 if(game.turn()!=='w')return {summary:'지금은 상대 차례입니다. 응수가 끝나면 내 킹의 체크와 공격받는 말을 먼저 살펴보세요.',options:[]};
 const all=game.moves({verbose:true}),own=all.filter(m=>m.from===square);
 const names={p:'폰',n:'나이트',b:'비숍',r:'룩',q:'퀸',k:'킹'};
 const explain=m=>{
  const after=new Chess(game.fen());after.move({from:m.from,to:m.to,promotion:m.promotion});
  const canBeTaken=after.moves({verbose:true}).some(r=>(r.isCapture()&&r.to===m.to)||(r.isEnPassant()&&r.to[0]+r.from[1]===m.to));
  let reason=m.isKingsideCastle()||m.isQueensideCastle()?'킹과 룩을 함께 옮기는 캐슬링을 검토합니다.':m.captured?`상대 ${names[m.captured]}을 잡는 선택입니다.`:['n','b'].includes(m.piece)&&['1','8'].includes(m.from[1])?'뒷줄의 말을 꺼내 활동할 공간을 만듭니다.':['d4','e4','d5','e5'].includes(m.to)?'중앙 공간을 차지하는 선택입니다.':'말의 위치를 바꾸는 합법적인 선택입니다.';
  if(after.inCheck())reason+=' 상대에게 체크를 겁니다.';
  reason+=canBeTaken?' 이동 직후 상대가 이 말을 잡을 수 있으므로 교환 결과를 확인하세요.':' 이동 직후 이 말을 잡는 상대의 합법 수는 없지만 다음 위협도 살펴보세요.';
  const center=3.5-Math.abs('abcdefgh'.indexOf(m.to[0])-3.5)+3.5-Math.abs(Number(m.to[1])-4.5);
  const score=(m.captured?30:0)+(m.isKingsideCastle()||m.isQueensideCastle()?25:0)+(['n','b'].includes(m.piece)&&['1','8'].includes(m.from[1])?15:0)+center-(canBeTaken?40:0);
  return {from:m.from,to:m.to,promotion:m.promotion||'',title:`${names[m.piece]} ${m.from} → ${m.to}${m.promotion?' · '+names[m.promotion]+' 승격':''}`,reason,score};
 };
 let summary='',choices=own;
 if(game.inCheck())summary=own.length?'내 킹이 체크입니다. 선택한 말로 체크를 해소할 수 있는 합법 수부터 비교하세요.':'내 킹이 체크이고 이 말로는 해소할 수 없습니다. 킹이나 다른 말의 대응을 먼저 확인하세요.';
 else if(!own.length)summary='이 말은 현재 이동할 수 없습니다. 길을 막는 동료를 전개하거나 다른 말로 대응할 수 있습니다.';
 else summary={p:'폰은 뒤로 돌아오지 못합니다. 중앙 공간을 얻는 이점과 이동 뒤 잡힐 위험을 함께 비교하세요.',n:'나이트는 중앙 가까이에서 더 많은 칸을 공격합니다. 이동 뒤 상대에게 잡히는지도 확인하세요.',b:'열린 대각선으로 활동할 곳을 찾으세요. 다른 말을 뛰어넘을 수 없고 도착한 칸의 안전도 확인해야 합니다.',r:'열린 가로줄·세로줄을 살펴보세요. 초반에는 룩을 서두르기보다 다른 말 전개와 캐슬링 준비도 검토하세요.',q:'퀸은 강한 말이므로 보호 없이 깊게 들어가지 않도록 하세요. 다른 말과 함께 공격할 수 있는지 비교하세요.',k:'킹의 안전이 먼저입니다. 공격받는 칸으로는 갈 수 없으며 캐슬링이 가능하면 그쪽도 검토하세요.'}[piece.type];
 if(!own.length){
  const at=square.charCodeAt(0),rank=Number(square[1]);let directions=[];
  if(['b','q','k'].includes(piece.type))directions.push([1,1],[-1,1],[1,-1],[-1,-1]);
  if(['r','q','k'].includes(piece.type))directions.push([1,0],[-1,0],[0,1],[0,-1]);
  if(piece.type==='p')directions=[[0,1]];
  const blockers=directions.map(([x,y])=>String.fromCharCode(at+x)+(rank+y)).filter(s=>/^[a-h][1-8]$/.test(s)&&game.get(s)?.color==='w');
  const opening=all.filter(m=>blockers.includes(m.from));choices=opening.length?opening:all;
  if(choices.length)summary+=' 아래 예시는 이 말의 이동이 아니라 다른 동료로 둘 수 있는 수입니다.';
 }
 const options=choices.map(explain).sort((a,b)=>b.score-a.score).slice(0,2).map(({score,...option})=>option);
 return {summary,options,note:'합법 수와 현재 공격 관계로 고른 검토 예시입니다. 최선의 수 분석은 전체 후보 확인을 사용하세요.'};
}

export function pieceInfo(game,square){
 const piece=game.get(square);if(!piece)return null;
 const guide=PIECE_GUIDES[piece.type];const current=piece.color===game.turn();
 const moves=current?[...new Set(game.moves({square,verbose:true}).map(m=>m.to))]:[];
 const attackers=game.attackers(square,piece.color==='w'?'b':'w');
 let context=piece.color==='w'?'내 말입니다.':'상대 말입니다. 관찰만 할 수 있고 직접 움직일 수 없습니다.';
 if(game.isGameOver())context+=' 대국이 끝나 이동할 수 없습니다.';
 else if(current)context+=moves.length?` 현재 규칙상 가능한 도착 칸: ${moves.slice(0,8).join(', ')}${moves.length>8?', …':''}.`:' 현재 합법적으로 이동할 수 있는 칸이 없습니다. 다른 말의 위치와 킹의 안전을 확인하세요.';
 else context+=' 현재 이쪽의 차례가 아니므로 이동할 수 없습니다. 공격 관계는 차례와 별개로 살펴볼 수 있습니다.';
 if(attackers.length)context+=` ${attackers.join(', ')}의 상대 말이 이 칸에 공격선을 만듭니다.`;
 return {square,type:piece.type,color:piece.color,title:`${sideName(piece.color)} ${NAMES[piece.type]} · ${square}`,...guide,context,moves,advice:pieceAdvice(game,square)};
}

export class CoachGame {
 constructor(engine=null){this.engine=engine;this.game=new Chess();this.mode='home';this.lesson=null;this.done=false;this.hintLevel=0;this.feedback='';this.revision=0;this.requestId=0;this.busy=false;this.candidates=[];this.lastMove=null;this.lastReply='';this.showHints=false;this.analysisError='';this.startFen=this.game.fen();this.theme='';this.autoReply=false;this.replyPending=false;this.replyTimer=null;this.storyCache=null;}
 reset(mode='play',lessonId='',theme=''){
  if(!['','looking-glass'].includes(theme))throw Error('Unknown theme');
  this.cancelReply();
  const lesson=LESSONS.find(l=>l.id===lessonId)||null;
  if(mode==='lesson'&&!lesson)throw Error('연습 주제를 찾을 수 없습니다.');
  const next=new Chess(lesson?.fen);this.requestId++;
  this.game=next;this.startFen=next.fen();this.theme=mode==='play'?theme:'';this.autoReply=!!this.theme;this.storyCache=null;this.mode=mode;this.lesson=lesson;this.done=false;this.hintLevel=0;this.feedback='';this.lastMove=null;this.lastReply='';this.candidates=[];this.busy=false;this.showHints=false;this.analysisError='';this.revision++;
 }
 move(from,to,promotion='q'){
  if(this.mode==='home'||this.busy||this.game.isGameOver()||this.done)return {error:'진행 중인 차례를 확인하세요.'};
  if(this.mode==='play'&&this.game.turn()!=='w')return {error:'상대의 차례입니다.'};
  const preview=clone(this.game);let m;
  try{m=preview.move({from,to,promotion});}catch{return {error:'이동할 수 없는 칸입니다. 킹의 안전과 말의 이동 규칙을 확인하세요.'};}
  if(this.lesson){
   const goal=this.lesson.goal;
   const success=goal==='escape'||(goal==='mate'?preview.isCheckmate():goal.includes(uci(m)));
   if(!success){this.feedback='합법적인 수이지만 이번 과제의 목표와 다릅니다. 힌트를 보거나 다른 수를 시도하세요.';this.revision++;return {error:''};}
  }
  const explanation=describeMove(this.game,uci(m));this.game.move({from,to,promotion});this.lastMove={from,to};this.feedback=this.lesson?this.lesson.after:explanation.detail;
  this.done=!!this.lesson;this.candidates=[];this.showHints=false;this.requestId++;this.revision++;
  if(this.theme&&this.autoReply&&!this.game.isGameOver())this.scheduleReply();
  return {error:'',events:[{type:'move',from,to}]};
 }
 async analyze(){
  if(this.mode!=='play'||this.game.turn()!=='w'||this.game.isGameOver())return;
  if(!this.engine){this.analysisError='분석 엔진을 사용할 수 없습니다. 새로 고침해 주세요.';this.revision++;return;}
  const fen=this.game.fen(),id=++this.requestId;this.busy=true;this.analysisError='';this.revision++;
  try{
   const lines=await this.engine.analyze(fen,3,8);
   if(id!==this.requestId||fen!==this.game.fen())return;
   const legal=new Set(this.game.moves({verbose:true}).map(uci));
   this.candidates=lines.filter(l=>legal.has(l.move)).slice(0,3).map((l,i)=>({...describeMove(this.game,l.move),rank:i+1,score:l.score,pv:l.pv}));
   if(!this.candidates.length)this.analysisError='현재 국면의 후보를 받지 못했습니다. 다시 분석해 주세요.';
  }catch(e){if(id===this.requestId)this.analysisError='분석에 실패했습니다. 다시 분석하거나 기본 이동을 계속할 수 있습니다.';}
  finally{if(id===this.requestId){this.busy=false;this.revision++;}}
 }
 async reply(){
  if(this.mode!=='play'||this.game.turn()!=='b'||this.game.isGameOver()||this.busy)return;
  this.cancelReply();
  if(!this.engine){this.analysisError='상대 엔진을 사용할 수 없습니다. 다시 시도해 주세요.';this.revision++;return;}
  const fen=this.game.fen(),id=++this.requestId;this.busy=true;this.analysisError='';this.revision++;
  try{
   const lines=await this.engine.analyze(fen,1,5);
   if(id!==this.requestId||fen!==this.game.fen())return;
   const text=lines[0]?.move;const explanation=describeMove(this.game,text);let m;
   try{m=this.game.move(text);}catch{throw Error('Engine supplied an illegal move');}
   this.lastMove={from:m.from,to:m.to};this.lastReply=`상대 ${explanation.title}\n${explanation.detail}`;
   const danger=threats(this.game,'w');this.feedback=this.game.inCheck()?'내 킹이 체크입니다. 킹 이동·잡기·막기 중 합법적인 대응을 먼저 찾으세요.':danger.length?`${danger[0].text}\n피하기·지키기·상대 공격 말 잡기를 비교해 보세요.`:'바로 공격받는 내 말이 있는지 확인하고, 기물 전개와 중앙을 검토하세요.';
  }catch(e){if(id===this.requestId)this.analysisError='상대 수를 처리하지 못했습니다. 상대 계속 버튼으로 다시 시도하세요.';}
  finally{if(id===this.requestId){this.busy=false;this.revision++;}}
 }
 cancelReply(){if(this.replyTimer!==null)clearTimeout(this.replyTimer);this.replyTimer=null;this.replyPending=false;}
 scheduleReply(){
  this.cancelReply();const fen=this.game.fen(),id=this.requestId;this.replyPending=true;this.revision++;
  this.replyTimer=setTimeout(()=>{this.replyTimer=null;this.replyPending=false;if(id===this.requestId&&fen===this.game.fen())void this.reply();},450);
 }
 setAuto(enabled){
  if(this.busy)return {error:'현재 응수가 끝난 뒤 바꿔 주세요.'};
  this.autoReply=!!enabled;this.cancelReply();this.revision++;
  if(this.autoReply&&this.theme&&this.game.turn()==='b'&&!this.game.isGameOver())this.scheduleReply();return {error:''};
 }
 story(){if(!this.theme)return null;const key=this.startFen+this.game.fen()+this.game.history().join(" ");if(this.storyCache?.key!==key)this.storyCache={key,value:storyFor(this.game,this.startFen)};return this.storyCache.value;}
 inspect(square){const info=pieceInfo(this.game,square);if(!info)return null;info.canAnalyze=this.mode==='play'&&this.game.turn()==='w'&&!this.game.isGameOver()&&!this.busy&&!this.replyPending&&this.engine?.status==='준비됨';const actor=this.story()?.characters.find(a=>a.alive&&a.square===square);return actor?{...info,title:actor.name+' · '+NAMES[info.type]+' · '+square,bio:actor.bio,characterId:actor.id,side:actor.color==='w'?'흰 편':'붉은 편'}:info;}
 undo(){
  this.cancelReply();this.requestId++;this.busy=false;
  if(!this.game.history().length)return;
  this.game.undo();if(this.mode==='play'&&this.game.turn()==='b'&&this.game.history().length)this.game.undo();
  this.done=false;this.candidates=[];this.feedback='이전 국면입니다. 다른 선택을 직접 비교해 보세요.';this.lastReply='';this.lastMove=null;this.analysisError='';this.revision++;
 }
 hint(){this.showHints=true;this.hintLevel++;this.revision++;if(this.mode==='play')void this.analyze();}
 dispatch(command){
  try{
   switch(command.type){
    case 'start':this.reset(command.mode||'play',command.lesson||'',command.theme||'');break;
    case 'move':return this.move(command.from,command.to,command.promotion||'q');
    case 'reply':void this.reply();break;
    case 'auto':return this.setAuto(command.enabled);
    case 'hint':this.hint();break;
    case 'undo':this.undo();break;
    case 'home':this.cancelReply();this.requestId++;this.busy=false;this.mode='home';this.revision++;break;
    default:return {error:'알 수 없는 요청입니다.'};
   }return {error:'',events:[]};
  }catch(e){return {error:'요청을 처리할 수 없습니다.'};}
 }
 snapshot(){return {start:this.startFen,moves:this.game.history({verbose:true}).map(uci),mode:this.mode,lesson:this.lesson?.id||'',theme:this.theme,autoReply:this.autoReply};}
 restore(saved){
  try{
   if(!['play','lesson','home'].includes(saved.mode)||!Array.isArray(saved.moves)||saved.moves.length>2000)throw Error();
   const lesson=LESSONS.find(l=>l.id===saved.lesson)||null;
   if(saved.mode==='lesson'&&(!lesson||saved.start!==lesson.fen))throw Error();
   const theme=saved.theme||'';if(!['','looking-glass'].includes(theme)||(theme&&saved.start!==new Chess().fen()))throw Error();
   const next=new Chess(saved.start);for(const move of saved.moves)next.move(move);
   this.cancelReply();this.requestId++;this.game=next;this.startFen=saved.start;this.theme=theme;this.autoReply=!!theme&&saved.autoReply!==false;this.storyCache=null;this.mode=saved.mode;this.lesson=lesson;this.done=!!lesson&&saved.moves.length>0;this.busy=false;this.feedback='저장한 국면을 불러왔습니다.';this.candidates=[];this.lastMove=null;this.lastReply='';this.analysisError='';this.revision++;if(this.autoReply&&this.mode==='play'&&this.game.turn()==='b'&&!this.game.isGameOver())this.scheduleReply();return '';
  }catch{return '저장된 기보를 확인해 주세요.';}
 }
 view(){
  let status=this.game.isCheckmate()?(this.game.turn()==='w'?'상대 승리 · 체크메이트':'내 승리 · 체크메이트'):this.game.isStalemate()?'무승부 · 스테일메이트':this.game.isDraw()?'무승부':this.game.turn()==='w'?'내 차례 · 흰색':'상대 차례 · 검은색';
  if(this.theme)status=status.replace('검은색','붉은 편').replace('흰색','흰 편');
  return {mode:this.mode,revision:this.revision,fen:this.game.fen(),board:this.game.board().flat().filter(Boolean),turn:this.game.turn(),legal:this.game.moves({verbose:true}).map(m=>({from:m.from,to:m.to,promotion:m.promotion||'',san:m.san})),threats:threats(this.game,'w'),check:this.game.inCheck(),over:this.game.isGameOver(),status,busy:this.busy||this.replyPending,theme:this.theme,autoReply:this.autoReply,story:this.story(),storyContent:{title:STORY_CONTENT.title,intro:STORY_CONTENT.intro,rule:STORY_CONTENT.rule},engineStatus:this.engine?.status||'없음',analysisError:this.analysisError,candidates:this.showHints?this.candidates:[],lastMove:this.lastMove,lastReply:this.lastReply,feedback:this.feedback,history:this.game.history(),lesson:this.lesson?{id:this.lesson.id,title:this.lesson.title,prompt:this.lesson.prompt,done:this.done,hint:this.hintLevel?this.lesson.hints[Math.min(this.hintLevel-1,this.lesson.hints.length-1)]:''}:null,lessons:LESSONS.map(l=>({id:l.id,title:l.title,topic:l.topic}))};
 }
}
