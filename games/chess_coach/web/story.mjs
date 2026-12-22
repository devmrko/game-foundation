import {Chess} from 'chess.js';
import {LOOKING_GLASS as CONTENT} from './looking-glass-content.mjs';
const ROLE={p:'폰',n:'나이트',b:'비숍',r:'룩',q:'퀸',k:'킹'};
export function storyFor(game,start){
 const replay=new Chess(start),occupants=new Map(),characters=[],log=[];
 const add=(id,title,text,ply)=>{if(!log.some(b=>b.id===id))log.push({id,title,text,ply});};
 for(const p of replay.board().flat().filter(Boolean)){
  const key=CONTENT.ranks[p.square[1]]?.['abcdefgh'.indexOf(p.square[0])];const cast=CONTENT.cast[key];
  const actor={id:p.color+'-'+p.square,character:key||'',name:cast?.[0]||ROLE[p.type],bio:cast?.[1]||'',square:p.square,initialSquare:p.square,color:p.color,role:p.type,alive:true};
  occupants.set(p.square,actor);characters.push(actor);
 }
 add('arrival','거울 너머의 체스판','흰 편의 동료들이 모두 모였습니다. 말을 눌러 인물을 살펴보고 첫 수를 두세요.',0);
 const moves=game.history({verbose:true});
 for(let i=0;i<moves.length;i++){
  const m=moves[i],actor=occupants.get(m.from);const captureSquare=m.isEnPassant()?m.to[0]+m.from[1]:m.to;const captured=occupants.get(captureSquare);
  if(captured){captured.alive=false;captured.square='';occupants.delete(captureSquare);if(captured.character==='alice')add('alice-exit','앨리스가 물러난 뒤에도','앨리스가 판에서 물러났습니다. 흰 왕과 남은 동료로 대국을 계속할 수 있습니다.',i+1);add('exchange','길을 두고 벌이는 교환',`${actor?.name||ROLE[m.piece]}의 ${m.san}. ${captured.name}이 판에서 물러났습니다. 남은 동료로 대국을 계속하세요.`,i+1);}
  if(actor){occupants.delete(m.from);actor.square=m.to;actor.role=m.promotion||m.piece;occupants.set(m.to,actor);}
  if(m.isKingsideCastle()||m.isQueensideCastle()){
   const rank=m.from[1],from=(m.isKingsideCastle()?'h':'a')+rank,to=(m.isKingsideCastle()?'f':'d')+rank,rook=occupants.get(from);
   if(rook){occupants.delete(from);rook.square=to;occupants.set(to,rook);}
   add('castle','왕과 동료가 자리를 바꾸다',`${actor?.name||'킹'}과 룩이 캐슬링했습니다. 킹의 안전을 살피며 동료의 길도 여세요.`,i+1);
  }
  replay.move({from:m.from,to:m.to,promotion:m.promotion});
  if(i===0)add('garden','첫 번째 경계를 넘어',`${actor?.name||ROLE[m.piece]}이 ${m.from}에서 ${m.to}로 움직였습니다. 정원의 길이 열리기 시작합니다.`,1);
  if(i===5)add('company','각자의 길을 가진 동료들','멀리 가는 말, 뛰어넘는 말, 한 칸씩 전진하는 말. 서로 다른 이동으로 길을 만들되 흰 왕을 지켜야 합니다.',6);
  if(replay.inCheck())add('check','왕에게 닿은 공격선',`${replay.turn()==='w'?'흰 왕':'붉은 왕'}이 체크입니다. 킹 이동·공격 말 잡기·공격선 막기 중 합법적인 대응을 찾아야 합니다.`,i+1);
  if(m.promotion)add('promotion-'+(actor?.id||i),'마지막 경계에서',`${actor?.name||'폰'}이 ${m.to}에 도착해 ${ROLE[m.promotion]}으로 승격했습니다. 인물은 그대로이고 이동 역할이 바뀝니다.`,i+1);
 }
 let outcome=null;
 if(game.isGameOver()){
  const won=game.isCheckmate()&&game.turn()==='b',lost=game.isCheckmate()&&game.turn()==='w';
  const reason=game.isCheckmate()?'체크메이트':game.isStalemate()?'스테일메이트':game.isThreefoldRepetition()?'같은 국면 세 번 반복':game.isInsufficientMaterial()?'체크메이트할 기물 부족':game.isDrawByFiftyMoves()?'50수 규칙':'무승부';
  outcome={reason,result:won?'win':lost?'loss':'draw',title:won?'흰 편의 승리':lost?'붉은 편의 승리':'무승부',text:won?'붉은 왕이 체크를 피할 길을 찾지 못했습니다. 흰 편의 한 판이 끝났습니다. 이번 기보를 되돌려 선택을 비교하거나 새 대국을 시작하세요.':lost?'흰 왕이 체크를 피할 길을 찾지 못했습니다. 앨리스의 이번 대국은 여기서 끝납니다. 되돌려 다른 대응을 찾거나 처음부터 다시 두세요.':`이번 대국은 ${reason}으로 끝났습니다. 기보를 되돌려 다른 선택을 살펴보세요.`};
  add('ending',outcome.title,outcome.text,moves.length);
 }
 return {id:CONTENT.id,title:CONTENT.title,current:log.at(-1),log,characters,outcome,alive:characters.filter(c=>c.alive).length};
}
export {CONTENT as STORY_CONTENT};
