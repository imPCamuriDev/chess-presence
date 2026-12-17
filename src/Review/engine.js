import {Chess} from './chess.js'

export function parseGame(pgn) {
  const game = new Chess()
  const clean = pgn.replace(/^\uFEFF/,'').trim()
  if (!/(?:^|\s)(1-0|0-1|1\/2-1\/2)$/.test(clean) || (clean.match(/^\[Event /gm)||[]).length>1)
    throw Error('Use um PGN de uma única partida concluída, com resultado no final.')
  try { game.loadPgn(clean) } catch { throw Error('PGN inválido ou variante não suportada.') }
  const moves=game.history({verbose:true})
  if (!moves.length) throw Error('Nenhum lance encontrado.')
  return {moves,headers:game.getHeaders()}
}

export class Engine {
  constructor() {
    this.worker=new Worker('stockfish-19-lite-single.js')
    this.worker.onerror=()=>this.fail?.(Error('Falha ao carregar Stockfish.'))
    this.worker.onmessage=({data})=>this.read?.(data)
  }
  stop() { this.fail?.(Error('Análise interrompida.')); this.worker.terminate() }
  command(command,done) {
    return new Promise((resolve,reject)=>{
      const timer=setTimeout(()=>this.fail(Error('O motor demorou a responder.')),25000)
      this.fail=e=>{clearTimeout(timer); reject(e)}
      this.read=line=>{
        const answer=done(line)
        if(answer){ clearTimeout(timer); resolve(answer) }
      }
      this.worker.postMessage(command)
    })
  }
  async start() {
    await this.command('uci',s=>s==='uciok')
    await this.command('isready',s=>s==='readyok')
  }
  async evaluate(start,history,fen) {
    const pos=new Chess(fen), sign=pos.turn()==='w'?1:-1
    if(pos.isCheckmate()) return {cp:-sign*10000,mate:0,pv:[]}
    if(pos.isDraw()) return {cp:0,pv:[]}
    this.worker.postMessage('position fen '+start+(history.length?' moves '+history.join(' '):''))
    let score
    const result=await this.command('go nodes 45000',line=>{
      const m=line.match(/score (cp|mate) (-?\d+).* pv (.+)/)
      if(m) {
        const n=Number(m[2])*sign
        score={cp:m[1]==='mate'?Math.sign(n)*(10000-Math.abs(n)):n,
          mate:m[1]==='mate'?n:null,pv:m[3].trim().split(/\s+/)}
      }
      return line.startsWith('bestmove') && (score||{error:true})
    })
    if(result.error) throw Error('Posição sem avaliação.')
    return result
  }
}

export function variation(fen,pv) {
  const board=new Chess(fen), line=[]
  for(const uci of pv.slice(0,5)) {
    const move=board.move(uci)
    line.push(move)
  }
  return line
}

const value={p:1,n:3,b:3,r:5,q:9,k:0}
export function classify(move,before,after) {
  const sign=move.color==='w'?1:-1
  const chance=cp=>100/(1+Math.exp(-sign*cp/300))
  const loss=Math.max(0,chance(before.cp)-chance(after.cp))
  const line=variation(move.before,before.pv)
  const best=move.lan===before.pv[0]
  const reply=after.pv.length?variation(move.after,after.pv)[0]:null
  // A candidate sacrifice must survive the engine's preferred capture.
  const sacrifice=reply?.to===move.to && reply.captured===move.piece &&
    value[move.piece]-(value[move.captured]||0)>=2 && !move.promotion &&
    !line[2]?.captured && new Chess(move.before).moves().length>1
  const rank=best && sacrifice && loss<=2 && sign*after.cp>=-40 ? 0 :
    best?1:loss<=1.5?2:loss<=4?3:loss<=7?4:loss<=12?5:loss<=22?6:7
  return {move,before,after,line,rank,reply,loss}
}
export const labels=['Brilhante','Melhor','Excelente','Bom','OK','Imprecisão','Erro','Erro grave']
export const colors=['#53e6ed','#8fe6a9','#b7dd89','#99c3fb','#c5cbd4','#f1cf76','#ffa06d','#ff7878']
