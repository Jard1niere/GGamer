'use strict';

let selectedHomeId;
let disposeHome;
let updateHome;
function stopHome() {
  disposeHome?.();
  disposeHome = updateHome = undefined;
}

function renderHome() {
  const games = [...state.Games].sort((a, b) => (b.LastPlayed || b.Added || '').localeCompare(a.LastPlayed || a.Added || ''));
  const total = games.length;
  if (!total) {
    content.append($('empty-library').content.cloneNode(true));
    content.querySelector('[data-import]').addEventListener('click', chooseFolder);
    return;
  }
  const wrap = element('section', 'coverflow');
  wrap.setAttribute('aria-label', '游戏海报 Cover Flow');
  const scene = element('div', 'flow-scene');
  scene.tabIndex = 0;
  scene.setAttribute('role', 'group');
  scene.setAttribute('aria-label', '拖动或使用左右方向键浏览游戏');
  const controls = element('div', 'flow-controls');
  const previous = iconButton('上一部游戏', 'left', () => select(target - 1));
  const next = iconButton('下一部游戏', 'right', () => select(target + 1));
  const count = element('span', 'flow-count');
  controls.append(previous, count, next);
  previous.disabled = next.disabled = total < 2;
  const info = element('div', 'flow-info');
  const copy = element('div','flow-copy');
  copy.setAttribute('aria-live','polite');
  const heading = element('h2');
  const developer = element('p', 'field-note');
  copy.append(heading,developer);
  const actions = element('div', 'detail-buttons');
  const play = button('', 'button primary', event => {
    const game = games[mod(active)];
    if (game.Exe || game.SteamAppId) runBusy(event.currentTarget, () => launch(game));
    else openDetail(game.Id);
  });
  const details = button('游戏详情','button secondary', () => openDetail(games[mod(active)].Id));
  actions.append(play,details);
  info.append(copy,actions);
  wrap.append(scene,controls,info);
  content.append(wrap);
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const cards = new Map();
  const radius = 3;
  const mod = n => ((n % total) + total) % total;
  let target = Math.max(0,games.findIndex(game => game.Id === selectedHomeId));
  let position = target, active, width = 240, pitch = 160, dragging, frame = 0, spring, wheel = 0, lastWheel = -Infinity;
  let lastStep = -Infinity, lastLabel = '', pointerX = 0;
  function describe() {
    const game = games[mod(active)];
    selectedHomeId = game.Id;
    heading.textContent = game.Title;
    const meta = [];
    if (game.Developer) meta.push(game.Developer);
    if (game.SteamAppId) meta.push('Steam');
    if (game.PlayedSeconds > 0) meta.push('已游玩 ' + formatDuration(game.PlayedSeconds));
    developer.textContent = meta.join('  ·  ');
    developer.hidden = !meta.length;
    const label = steamButtonText(game);
    if (label !== lastLabel) {
      lastLabel = label;
      play.replaceChildren(icon(game.Exe || game.SteamAppId ? 'play' : 'folder'),document.createTextNode(label));
      icons(play);
    }
    count.textContent = (mod(active) + 1) + ' / ' + total;
    if(total<=6){previous.disabled = active===0;next.disabled = active===total-1;}
  }
  function updateCards(nearest) {
    const before = total <= 6 ? Math.min(nearest,3) : radius;
    const after = total <= 6 ? Math.min(total-nearest-1,3) : radius;
    const visible = new Set();
    for (let n = nearest-before; n <= nearest+after; n++) visible.add(mod(n));
    for (const [i,card] of cards) {
      if (!visible.has(i)) {card.remove(); cards.delete(i);}
    }
    for (let n = nearest-before; n <= nearest+after; n++) {
      const i = mod(n);
      let card = cards.get(i);
      if (!card) {
        card = element('button','flow-card');
        card.type = 'button';
        card.tabIndex = -1;
        card.setAttribute('aria-label',games[i].Title);
        card.append(poster(games[i]));
        card.addEventListener('click', event => {
          if (event.detail === 0) select(card.slotIndex, true);
        });
        cards.set(i,card);
        scene.append(card);
        icons(card);
      }
      card.slotIndex = n;
      card.setAttribute('aria-pressed', String(n === nearest));
      card.style.zIndex = String(10 - Math.abs(n - nearest));
    }
    active = nearest;
    describe();
  }
  function draw(value) {
    position = value;
    const nearest = Math.round(value);
    if (nearest !== active) updateCards(nearest);
    for (const card of cards.values()) {
      const offset = card.slotIndex - value;
      const d = Math.abs(offset), side = Math.sign(offset), a = Math.min(d,1);
      const x = side * (a * pitch + Math.max(0,d-1) * width * .48);
      const angle = reduced.matches ? 0 : -side * (39*a + 5*Math.min(2,Math.max(0,d-1)));
      const depth = reduced.matches ? 0 : -width * (.38*a+.23*Math.max(0,d-1));
      const scale = reduced.matches ? 1 : 1 - .066*a - .035*Math.max(0,d-1);
      card.style.transform = 'translate3d('+x.toFixed(2)+'px,0,'+depth.toFixed(2)+'px) rotateY('+Number(angle.toFixed(2))+'deg) scale('+scale.toFixed(4)+')';
      card.style.opacity = String(Math.max(0,1-.085*a-.175*Math.max(0,d-1)-.4*Math.max(0,d-3)));
    }
  }
  // Solve the spring from elapsed time, independent of the display's refresh interval.
  function tick(now) {
    frame=0;
    if (dragging) {
      if (dragging.moved) {
        let value = dragging.origin - (pointerX - dragging.start) / pitch;
        if (total<=6) value = value<0 ? Math.max(-.36,value*.16) : value>total-1 ? total-1+Math.min(.36,(value-total+1)*.16) : value;
        draw(value);
      }
      return;
    }
    if (!spring) return;
    const t=Math.max(0,(now-spring.start)/1000);
    const {a,b,w}=spring;
    const decay=Math.exp(-w*t);
    const delta=(a+b*t)*decay;
    spring.speed=(b-w*(a+b*t))*decay;
    if (t>.65 || (Math.abs(delta)<.0004 && Math.abs(spring.speed)<.018)) {
      draw(target);
      spring=undefined;
      return;
    }
    draw(target+delta);
    frame=requestAnimationFrame(tick);
  }
  function schedule() {if (!frame) frame=requestAnimationFrame(tick);}
  function select(n,instant=false,velocity=spring?.speed||0) {
    target=total<=6 ? Math.max(0,Math.min(total-1,n)) : n;
    if (instant||reduced.matches||document.hidden||Math.abs(target-position)<.0001) {
      spring=undefined;
      draw(target);
      return;
    }
    const w=23, a=position-target;
    spring={a,b:Math.max(-8,Math.min(8,velocity))+w*a,w,start:performance.now(),speed:velocity};
    schedule();
  }
  const resize = new ResizeObserver(entries => {
    const {width:w,height:h}=entries[0].contentRect;
    width = Math.floor(Math.max(100,Math.min(342,w*(total===1 ? .52 : .322),(h-32)/1.5)));
    pitch = width*.865;
    scene.style.setProperty('--flow-width',width+'px');
    draw(position);
  });
  resize.observe(scene);
  scene.addEventListener('keydown',event=>{
    const keys={ArrowLeft:target-1,ArrowRight:target+1,Home:0,End:total-1};
    if(Object.hasOwn(keys,event.key)){event.preventDefault();select(keys[event.key],true);}
    else if(event.key==='Enter')openDetail(games[mod(active)].Id);
  });
  scene.addEventListener('wheel',event=>{
    if (event.ctrlKey||total<2||dragging) return;
    const delta = Math.abs(event.deltaX)>Math.abs(event.deltaY)?event.deltaX:event.deltaY;
    if(!delta)return;
    event.preventDefault();
    const now=event.timeStamp;
    if(now-lastWheel>110 || Math.sign(wheel)!==Math.sign(delta))wheel=0;
    lastWheel=now;
    wheel+=delta*(event.deltaMode ? 32 : 1);
    if(Math.abs(wheel)>=38 && now-lastStep>85) {
      lastStep=now;
      select(target+Math.sign(wheel));
      wheel=0;
    }
  },{passive:false});
  scene.addEventListener('pointerdown',event=>{
    if(event.button!==0 || dragging || !event.isPrimary)return;
    const hit=event.target.closest('.flow-card');
    spring=undefined;
    pointerX=event.clientX;
    dragging={id:event.pointerId,start:pointerX,origin:position,time:event.timeStamp,last:pointerX,speed:0,moved:false,hit:hit?.slotIndex};
    scene.setPointerCapture(event.pointerId);
  });
  scene.addEventListener('pointermove',event=>{
    if(!dragging||event.pointerId!==dragging.id||total<2)return;
    pointerX=event.clientX;
    const dt=event.timeStamp-dragging.time;
    if(dt>0) {
      const speed=(dragging.last-pointerX)*1000/(dt*pitch);
      dragging.speed=dragging.speed*.45+speed*.55;
      dragging.last=pointerX;
      dragging.time=event.timeStamp;
    }
    if(Math.abs(pointerX-dragging.start)>6)dragging.moved=true;
    if(dragging.moved)schedule();
  });
  function release(event) {
    if(!dragging || event.pointerId!==dragging.id)return;
    const gesture=dragging;
    if(gesture.moved && frame){cancelAnimationFrame(frame);tick(event.timeStamp);}
    dragging=undefined;
    const speed = event.timeStamp-gesture.time>90 || event.type!=='pointerup' ? 0 : Math.max(-7,Math.min(7,gesture.speed));
    if(gesture.moved)select(Math.round(position+(reduced.matches?0:speed*.16)),false,speed);
    else select(event.type==='pointerup' && gesture.hit!=null ? gesture.hit : Math.round(position));
  }
  for(const name of ['pointerup','pointercancel','lostpointercapture'])scene.addEventListener(name,release);
  scene.addEventListener('dragstart',event=>event.preventDefault());
  function settle(){if(document.hidden||reduced.matches){dragging=undefined;select(target,true);}else draw(position);}
  reduced.addEventListener('change',settle);
  document.addEventListener('visibilitychange',settle);
  updateHome=next=>{
    if(next.length!==total)return false;
    const byId=new Map(next.map(g=>[g.Id,g]));
    if(games.some(g=>!byId.has(g.Id)))return false;
    games.forEach((old,i)=>{
      const g=byId.get(old.Id),card=cards.get(i);
      if(card && (g.Poster!==old.Poster || g.Title!==old.Title)){
        card.setAttribute('aria-label',g.Title);
        card.replaceChildren(poster(g));
        icons(card);
      }
      games[i]=g;
    });
    describe();
    return true;
  };
  disposeHome=()=>{
    if(frame)cancelAnimationFrame(frame);
    resize.disconnect();
    reduced.removeEventListener('change',settle);
    document.removeEventListener('visibilitychange',settle);
  };
  draw(target);
  icons(wrap);
}
