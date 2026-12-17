import {Chess} from './chess.js'
import {pieceIcon} from './pieces.js'
import {Engine,parseGame,classify,labels,colors} from './engine.js'
const $=id=>document.getElementById(id)
// WebView2 uses native messages. Linux serves the same UI on a private loopback URL.
const host=window.chrome?.webview ?? Object.assign(new EventTarget(),{
  async postMessage(message) {
    const automatic=message==='ready' && /^\?auto=\d+$/.test(location.search)
    if(!automatic && !/^[a-zA-Z0-9_-]{1,50}\/20\d\d\/(0[1-9]|1[0-2])$/.test(message)) return
    let data='{}'
    try {
      const response=await fetch(automatic?'./finished/'+location.search.slice(6):'./archive/'+message)
      if(response.ok) data=await response.text()
    } catch {}
    this.dispatchEvent(new MessageEvent('message',{data}))
  }
})
let engine,rows=[],index=-1,flipped=false,played=false,issues=false,archive=[]
let ply=0
const test=location.search.startsWith('?test')
const say=s=>$('state').textContent=s
const setProgress=n=>document.querySelector('progress').value=n
const score=s=>s.mate===0?'Mate':s.mate!=null?(s.mate>0?'+':'−')+'M'+Math.abs(s.mate):(s.cp>0?'+':'')+(s.cp/100).toFixed(2)
const name=m=>m.before.split(' ')[5]+(m.color==='w'?'. ':'… ')+m.san
const symbols=['!!','★','✓','✓','•','?!','?','??']
const badgeColors=['#159b9c','#78a63c','#77a361','#5285b6','#77858a','#d9a329','#e87a26','#d74740']
function badgeFor(rank) {
  const badge=document.createElement('b')
  badge.className='badge'
  badge.style.background=badgeColors[rank]
  badge.textContent=symbols[rank]
  badge.title=labels[rank]
  return badge
}
function board(fen,move,best,rank) {
  const pos=new Chess(fen)
  $('grid').replaceChildren()
  for(let n=0;n<64;n++){
    const i=flipped?63-n:n, x=i%8, y=Math.floor(i/8)
    const square='abcdefgh'[x]+(8-y), piece=pos.get(square)
    const cell=document.createElement('div')
    cell.dataset.square=square
    cell.dataset.index=n
    if((x+y)%2) cell.classList.add('dark')
    if(move && [move.from,move.to].includes(square)) cell.classList.add('marked')
    if(piece){
      cell.dataset.piece=piece.color+piece.type
      cell.append(pieceIcon(piece))
    }
    if(rank!=null && square===move.to){
      cell.append(badgeFor(rank))
    }
    function coordinate(cls,text){
      const tag=document.createElement('i')
      tag.className=cls
      tag.textContent=text
      cell.append(tag)
    }
    if(n%8===0) coordinate('rank',square[1])
    if(n>=56) coordinate('file',square[0])
    $('grid').append(cell)
  }
  const arrow=$('arrow')
  arrow.style.display=best?'':'none'
  if(!best) return
  arrow.setAttribute('fill',rank!=null?'#e33830':'#128347')
  const center=sq=>{
    const n=Number($('grid').querySelector('[data-square="'+sq+'"]').dataset.index)
    return [50+100*(n%8),50+100*Math.floor(n/8)]
  }
  const [x,y]=center(best.from),[tx,ty]=center(best.to)
  const distance=Math.hypot(tx-x,ty-y)
  arrow.setAttribute('transform','translate('+x+' '+y+') rotate('+Math.atan2(ty-y,tx-x)*180/Math.PI+')')
  const neck=distance-35
  arrow.setAttribute('d','M15 -8 H'+neck+' V-23 L'+distance+' 0 L'+neck+' 23 V8 H15 Z')
}
function names() {
  for(const [id,isWhite] of [['topName',flipped],['bottomName',!flipped]]){
    const label=document.createElement('span')
    label.textContent=isWhite?white:black
    $(id).replaceChildren(pieceIcon({type:'p',color:isWhite?'w':'b'}),label)
  }
}
function meter(ev) {
  $('meter').classList.toggle('reverse',flipped)
  const pct=ev?Math.max(6,Math.min(94,100/(1+Math.exp(-ev.cp/360)))):50
  $('balance').style.height=pct+'%'
  $('value').textContent=ev?score(ev).replace(/^\+/,'').replace(/(\.\d)\d$/,'$1'):''
  $('value').style.color=pct>=50?'#222':'white'
  $('value').style.top=(pct>=50)===flipped?'0':'auto'
  $('value').style.bottom=(pct>=50)===flipped?'auto':'0'
}
let white='Brancas',black='Pretas'
function actualReply(){
  const next=rows[index+1]
  const button=$('actual')
  button.hidden=!played||index<0||!next
  if(button.hidden) return
  const who=next.move.color==='w'?'Brancas':'Pretas'
  const grade=document.createElement('span')
  grade.style.color=colors[next.rank]
  grade.append(badgeFor(next.rank),labels[next.rank]+'  ›')
  button.replaceChildren(who+' jogaram '+next.move.san,grade)
}
$('actual').onclick=()=>{
  const i=index+1, next=rows[i]
  if(!next) return
  if(!visible(next)){
    $('side').value=''
    if(next.rank<5){issues=false;$('issues').classList.remove('on')}
    refresh(true)
  }
  select(i)
}
const visible=row=>(!$('side').value||row.move.color===$('side').value)&&(!issues||row.rank>=5)
function render(scroll=false) {
  const row=rows[index]
  actualReply()
  names()
  $('after').textContent=played||!row?'Ver sugestão':'Ver lance jogado'
  $('after').disabled=!row
  $('prev').disabled=!rows.slice(0,Math.max(index,0)).some(visible)
  $('next').disabled=!rows.slice(index+1).some(visible)
  document.querySelector('#list .active')?.classList.remove('active')
  $('variation').hidden=!row
  if(!row) {
    meter(null);board(new Chess().fen())
    return
  }
  const {move,before,after,line,rank,reply}=row
  const current=line[ply-1]
  const threat=rank>=5 && reply
  board(current?.after??(played?move.after:move.before),current??(played?move:null),played?threat:line[ply],played?rank:null)
  meter(ply?null:played?after:before)
  $('follow').disabled=ply===line.length
  $('rewind').disabled=!played&&!ply
  const title=document.createElement('b')
  title.style.color=colors[rank]
  title.textContent=name(move)+' · '+labels[rank]
  const note=document.createElement('div')
  if(played && threat){
    note.className='threat'
    note.textContent='↗ '+(reply.color==='w'?'Brancas':'Pretas')+' podem jogar '+reply.san+
      ' ('+reply.from+' → '+reply.to+')'+(reply.san.endsWith('#')?' · Mate':'')
  }else{
    note.textContent=rank===0?'Sacrifício com compensação na linha do motor.':
      rank===1?'Primeira opção do Stockfish.':
      'Em vez de '+move.san+', o motor prefere '+line[0].san+'.'
  }
  const heading=document.createElement('div'),ev=document.createElement('span')
  heading.className='heading'
  ev.textContent=score(before)+' → '+score(after)
  heading.append(title,ev)
  $('info').replaceChildren(heading,note,
    'Linha sugerida  ·  '+line.map((m,i)=>i===ply-1?'['+m.san+']':m.san).join('  '))
  row.button.classList.add('active')
  if(scroll) row.button.scrollIntoView({block:'nearest'})
}
function select(i) { index=i; played=true; ply=0; render(true) }
function refresh(reset=false) {
  const filtered=rows.filter(visible)
  $('summary').textContent=filtered.length+' lances   ·   '+filtered.filter(r=>r.rank<=2).length+
    ' excelentes ou melhores   ·   '+filtered.filter(r=>r.rank>=6).length+(filtered.filter(r=>r.rank>=6).length===1?' erro':' erros')
  if(reset) {
    $('list').replaceChildren(...filtered.map(r=>r.button))
    if(!filtered.length) $('info').textContent='Nenhum lance neste filtro.'
    select(rows.indexOf(filtered[0]))
  }
}
function append(row) {
  const button=row.button=document.createElement('button'), i=rows.length
  const label=document.createElement('span')
  label.append(badgeFor(row.rank),labels[row.rank]); label.style.color=colors[row.rank]
  const alt=document.createElement('span')
  alt.textContent='★ '+row.line[0].san
  button.append(name(row.move),label,alt)
  button.onclick=()=>select(i)
  rows.push(row)
  if(index>=0 && i===index+1) actualReply()
  if(visible(row)){
    $('list').append(button)
    if(index<0) select(i)
    else if(i>index) $('next').disabled=false
  }
  refresh()
}
function step(dir) {
  for(let i=index+dir;rows[i];i+=dir) if(visible(rows[i])) return select(i)
}
$('prev').onclick=()=>step(-1)
$('next').onclick=()=>step(1)
$('flip').onclick=()=>{flipped=!flipped;render()}
$('after').onclick=()=>{ply=0;played=!played;render()}
$('rewind').onclick=()=>{played=false;ply=0;render()}
$('follow').onclick=()=>{played=false;ply++;render()}
$('side').onchange=()=>refresh(true)
$('issues').onclick=()=>{ issues=!issues; $('issues').classList.toggle('on',issues);refresh(true) }
document.onkeydown=e=>{
  if(e.target.matches('input,select,textarea')) return
  if(e.key==='ArrowLeft') step(-1)
  if(e.key==='ArrowRight') step(1)
}
$('stop').onclick=()=>engine?.stop()
function imports(open){
  document.querySelector('form').hidden=!open
  $('open').setAttribute('aria-expanded',String(open))
  $('open').textContent=open?'Importar ⌃':'Importar ⌄'
}
$('open').onclick=()=>imports(document.querySelector('form').hidden)
async function analyze(pgn,user='') {
  let active
  try {
    const {moves,headers}=parseGame(pgn)
    imports(false)
    engine?.stop()
    active=engine=new Engine()
    white=headers.White && headers.White!=='?'?headers.White:'Brancas'
    black=headers.Black && headers.Black!=='?'?headers.Black:'Pretas'
    flipped=!!user && black.toLowerCase()===user.toLowerCase()
    $('side').value=''
    index=-1;rows=[];issues=false;played=false
    $('issues').classList.remove('on');$('list').replaceChildren()
    $('info').textContent='A seta verde mostra a melhor alternativa. As casas amarelas marcam o lance jogado.'
    $('stop').hidden=false;setProgress(0);refresh();render();board(moves[0].before)
    say('Preparando Stockfish…')
    await active.start()
    const start=moves[0].before,history=[]
    let before=await active.evaluate(start,history,start)
    for(const move of moves) {
      history.push(move.lan)
      const after=await active.evaluate(start,history,move.after)
      if(engine!==active) return
      append(classify(move,before,after))
      before=after
      setProgress(rows.length/moves.length)
      say('Analisando '+rows.length+' de '+moves.length)
    }
    say('Revisão concluída · '+headers.Result)
    if(test) {
      if(rows.length!==7 || rows[6].after.mate!==0 || rows[6].rank!==1) throw Error('Falha no mate')
      const cell=sq=>$('grid').querySelector('[data-square="'+sq+'"]')
      if(cell('e4').dataset.piece!=='wp'||cell('e2').dataset.piece||$('arrow').style.display!=='none') throw Error('Posição após e4 incorreta')
      for(const square of $('grid').children){
        const box=square.getBoundingClientRect()
        if(Math.abs(box.width-box.height)>.1||Math.abs(box.width*8-$('board').getBoundingClientRect().width)>.2) throw Error('Casas desiguais')
      }
      $('after').click()
      for(let i=0;i<2;i++){
        if(cell('e2').dataset.piece!=='wp') throw Error('Posição anterior incorreta')
        const arrow=$('arrow'),target=cell(rows[0].line[0].to).getBoundingClientRect()
        // Exclude the 16-unit closing edge at the tail before bisecting the outline.
        const tip=arrow.getPointAtLength((arrow.getTotalLength()-16)/2).matrixTransform(arrow.getScreenCTM())
        if(Math.hypot(tip.x-target.x-target.width/2,tip.y-target.y-target.height/2)>.25) throw Error('Seta desalinhada')
        $('flip').click()
      }
      $('follow').click()
      if(ply!==1) throw Error('Falha na variante')
      $('issues').click()
      if(!rows.some(r=>r.rank>=5)) throw Error('Falha na classificação')
      $('issues').click()
      select(5)
      $('flip').click()
      if($('arrow').getAttribute('fill')!=='#e33830'||rows[5].reply.to!=='f7'||$('actual').hidden||!$('actual').textContent.includes('Melhor')) throw Error('Falha na resposta adversária')
      $('actual').click()
      if(index!==6 || !cell('f7').querySelector('.badge') || $('arrow').style.display!=='none' || !$('actual').hidden) throw Error('Falha no selo da resposta')
      select(5)
      host.postMessage(location.search.includes('archive')?'hikaru/2025/01':'test:ok')
    }
  } catch(e) {
    if(active && engine!==active) return
    say(e.message)
    if(test) host.postMessage('test:'+e.message+' '+e.stack)
  } finally {
    if(active && active===engine){active.stop();engine=null;$('stop').hidden=true}
  }
}
$('paste').onclick=()=>document.querySelector('dialog').showModal()
$('cancel').onclick=()=>document.querySelector('dialog').close()
$('import').onclick=()=>{ $('cancel').click();analyze(document.querySelector('textarea').value) }
$('file').onchange=async e=>{
  const file=e.target.files[0]
  if(!file) return
  e.target.value=''
  if(file.size>2000000) return say('Selecione apenas uma partida.')
  await analyze(await file.text())
}
const now=new Date()
$('month').value=now.getFullYear()+'-'+String(now.getMonth()+1).padStart(2,'0')
$('user').value=localStorage.player||''
let player
document.querySelector('form').onsubmit=e=>{
  e.preventDefault()
  player=$('user').value.trim()
  localStorage.player=player
  $('search').disabled=true
  $('games').replaceChildren(new Option('Buscando…',''))
  host.postMessage(player+'/'+$('month').value.replace('-','/'))
}
host.addEventListener('message',e=>{
  $('search').disabled=false
  try {
    const data=JSON.parse(e.data)
    if(data.auto && data.pgn) {
      $('user').value=localStorage.player=data.auto
      $('month').value=data.month
      $('games').replaceChildren(new Option('Partida #'+data.id,''))
      analyze(data.pgn,data.auto)
      return
    }
    archive=data.games.filter(g=>g.rules==='chess'&&g.pgn&&g.end_time).reverse()
    if(test) {
      const game=parseGame(archive[0].pgn)
      host.postMessage(game.moves.length?'test:ok':'test:empty')
      return
    }
    $('games').replaceChildren(new Option(archive.length? 'Escolha entre '+archive.length+' partidas':'Nenhuma partida no mês',''))
    archive.forEach((g,i)=>$('games').add(new Option(new Date(g.end_time*1000).toLocaleString('pt-BR')+' · '+g.white.username+' × '+g.black.username+' · '+g.time_class,i)))
  } catch(e) { if(test) host.postMessage('test:'+e.message); $('games').replaceChildren(new Option('Falha ao buscar',''));say('Verifique o usuário e a conexão ou importe um PGN.') }
})
$('games').onchange=()=>{if($('games').value!=='') analyze(archive[$('games').value].pgn,player)}
render()
host.postMessage('ready')
if(test) analyze('[Result "1-0"]\n\n1. e4 e5 2. Bc4 Nc6 3. Qh5 Nf6 4. Qxf7# 1-0')
