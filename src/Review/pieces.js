// Original two-tone silhouettes in a shared 64-unit coordinate system.
const shapes={
  p:'<path d="M15 53Q15 47 23 43L27 32C15 26 20 10 32 10S49 26 37 32L41 43Q49 47 49 53Z"/><path d="M23 33H41"/>',
  r:'<path d="M16 50L21 43L22 25L14 20V8H22V14H28V8H36V14H42V8H50V20L42 25L43 43L48 50Z"/><path d="M21 25H43M20 43H44M15 20H49"/>',
  n:'<path d="M15 51C17 39 33 36 33 24L21 31Q18 35 13 33L8 28L22 12L21 5L30 9L36 5L37 10Q55 15 51 51Z"/><path d="M35 14Q49 22 45 43M10 29L14 27"/><circle class="ink" cx="24" cy="18" r="1.4"/>',
  b:'<path d="M16 50L19 45Q29 42 26 35C12 26 24 17 32 9C40 17 52 26 38 35Q35 42 45 45L48 50Z"/><circle cx="32" cy="8" r="4"/><path d="M36 15L29 26M23 35H41M21 42H43"/>',
  q:'<path d="M15 50L20 40L10 17L24 29L21 12L30 27L32 8L35 27L44 12L41 29L54 17L44 40L49 50Z"/><path d="M19 39Q32 35 45 39M19 44H45"/>'+[[10,17],[21,12],[32,8],[44,12],[54,17]].map(([x,y])=>'<circle cx="'+x+'" cy="'+y+'" r="3.4"/>').join(''),
  k:'<path d="M32 4V17M26 9H38" stroke-width="4"/><path d="M16 50L20 40C-1 21 15 14 26 23C22 12 42 12 38 23C49 14 65 21 44 40L48 50Z"/><path d="M26 23L32 35L38 23M19 40Q32 36 45 40M19 45Q32 41 45 45"/>'
}
export function pieceIcon(piece){
  const node=document.createElement('span')
  node.className='piece '+piece.color
  const inset=piece.type==='p'?5:0
  node.innerHTML='<svg viewBox="0 0 64 64" aria-hidden="true"><g stroke-linecap="round" stroke-linejoin="round" stroke-width="2.4">'+shapes[piece.type]+
    '<path d="M'+(12+inset)+' 57V54Q'+(12+inset)+' 50 '+(16+inset)+' 50H'+(48-inset)+'Q'+(52-inset)+' 50 '+(52-inset)+' 54V57Z"/></g></svg>'
  return node
}
