'use strict';

// The compositor interpolates press, hover and page transitions. Only the moving
// highlight needs pointer coordinates, at most once per display refresh.
const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');
const finePointer = matchMedia('(hover: hover) and (pointer: fine)');
const navMarker = document.querySelector('.nav-marker');
let revealAnimation;
let markerAnimation;
let markerTop = 0;

function moveMarker(animate) {
  const current = document.querySelector('.navigation:first-of-type [aria-current]');
  if (!current) {navMarker.hidden = true;return;}
  const top = current.offsetTop;
  const from = markerAnimation ? new DOMMatrixReadOnly(getComputedStyle(navMarker).transform).m42 : markerTop;
  const visible = !navMarker.hidden;
  navMarker.hidden = false;
  navMarker.style.height = current.offsetHeight + 'px';
  navMarker.style.width = current.offsetWidth + 'px';
  navMarker.style.left = current.offsetLeft + 'px';
  markerAnimation?.cancel();
  markerAnimation=undefined;
  navMarker.style.transform = 'translateY(' + top + 'px)';
  if (animate && visible && top !== from && !reducedMotion.matches && !document.documentElement.hasAttribute('data-keyboard')) {
    markerAnimation=navMarker.animate([{transform:'translateY('+from+'px)'},{transform:'translateY('+top+'px)'}],
      {duration:245,easing:'cubic-bezier(.2,.83,.26,1)'});
    markerAnimation.onfinish=()=>{markerAnimation=undefined;};
  }
  markerTop = top;
}
new ResizeObserver(()=>moveMarker(false)).observe(document.querySelector('.navigation'));
function glassTransition() {
  moveMarker(true);
  revealAnimation?.cancel();
  if (document.documentElement.hasAttribute('data-keyboard') || reducedMotion.matches) return;
  revealAnimation=content.animate([{opacity:.36,transform:'translate3d(0,6px,0)'},{opacity:1,transform:'translate3d(0,0,0)'}],
    {duration:205,easing:'cubic-bezier(.17,.81,.29,1)'});
}

(() => {
  const interactive = 'button:not([disabled]):not([data-window]):not(.flow-card), .game-card, .flow-card > .poster';
  let hovered, pressed, glow, rect, frame = 0, clientX, clientY;
  const rim=element('span','rim-light');
  rim.setAttribute('aria-hidden','true');
  const gleam=element('span','rim-gleam');
  rim.append(gleam);
  function paint() {
    frame = 0;
    if (!hovered?.isConnected || !glow) return;
    if(!rect)rect=hovered.getBoundingClientRect();
    const x=clientX-rect.left, y=clientY-rect.top;
    glow.style.transform='translate3d('+(x-80)+'px,'+(y-80)+'px,0)';
    gleam.style.transform='translate3d('+(x-90)+'px,'+(y-90)+'px,0)';
  }
  function point(event) {
    if(!finePointer.matches || reducedMotion.matches || event.pointerType==='touch')return;
    const target = event.target.closest(interactive);
    if (target !== hovered) {
      hovered?.removeAttribute('data-pointer-hover');
      hovered=target; rect=undefined;
      if(!target){rim.remove();return;}
      hovered.setAttribute('data-pointer-hover','');
      target.append(rim);
      glow=target.querySelector(':scope > .pointer-glow');
      if(!glow) {
        glow=element('span','pointer-glow');
        glow.setAttribute('aria-hidden','true');
        target.append(glow);
      }
    }
    if (!hovered) return;
    clientX=event.clientX;clientY=event.clientY;
    if(!frame)frame=requestAnimationFrame(paint);
  }
  function release(){
    if(!pressed)return;
    pressed.removeAttribute('data-pressed');
    pressed=undefined;
  }
  function reset(){
    release();
    hovered?.removeAttribute('data-pointer-hover');
    rim.remove();
    hovered=glow=rect=undefined;
    if(frame)cancelAnimationFrame(frame);
    frame=0;
  }
  document.addEventListener('pointerover',point,{passive:true});
  document.addEventListener('pointermove',point,{passive:true});
  document.addEventListener('pointerdown',event=>{
    if(event.button!==0 || reducedMotion.matches)return;
    release();
    pressed=event.target.closest(interactive);
    pressed?.setAttribute('data-pressed','');
  },true);
  document.addEventListener('pointerup',release,true);
  document.addEventListener('pointercancel',reset,true);
  document.addEventListener('pointerout',event=>{if(!event.relatedTarget)reset();});
  document.addEventListener('keydown',reset,true);
  document.addEventListener('scroll',()=>{rect=undefined;},{capture:true,passive:true});
  window.addEventListener('resize',()=>{rect=undefined;},{passive:true});
  window.addEventListener('blur',reset);
  reducedMotion.addEventListener('change',()=>{reset();revealAnimation?.cancel();moveMarker(false);});
  finePointer.addEventListener('change',reset);
})();
