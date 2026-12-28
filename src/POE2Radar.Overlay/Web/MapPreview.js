// Fixed sample, drawn from the same icon paths and rule matcher as the overlay.
const mapPreview=(()=>{
  const canvas=$('#cfgCanvas'),g=canvas.getContext('2d'),note=$('#cfgNote');
  const paths=new Map(),side=500;
  let model,revision=0,timer,anim,started=0,last=0,controller;
  const pos=[[66,66],[181,72],[313,64],[430,78],[83,180],[192,166],[301,178],[422,188],
    [66,292],[180,317],[314,310],[437,294],[83,421],[196,413],[308,430],[417,417]];
  const rgb=c=>c.slice(1).match(/../g).map(v=>parseInt(v,16));
  function edge(t,ms){
    if(t.outlinePreset!==3)return [t.edgeColor,'#100B24','#FFFF60'][t.outlinePreset];
    const clock=ms/t.rainbowStepMs,k=Math.floor(clock),colors=t.rainbowColors;
    const a=rgb(colors[k%colors.length]),b=rgb(colors[(k+1)%colors.length]);
    let u=Math.max(0,(clock-k-.8)*5);u=u*u*(3-2*u);
    return '#'+a.map((v,i)=>Math.round(v+(b[i]-v)*u).toString(16).padStart(2,'0')).join('');
  }
  function contrast(border,active){
    const distance=(a,b)=>rgb(a).reduce((s,n,i)=>s+(n-rgb(b)[i])**2,0);
    const score=c=>Math.min(distance(c,border),distance(c,active));
    return ['#FFA61F','#FF59B8','#6BFF45','#FFFFFF','#8775FF'].reduce((a,b)=>score(a)>=score(b)?a:b);
  }
  function dot(x,y,r,color){
    g.fillStyle=color;g.beginPath();g.arc(x,y,r,0,Math.PI*2);g.fill();
  }
  function icon(shape,size,color){
    if(shape==='Triad'){
      g.save();g.scale(size/10,size/10);
      for(const [ink,w,r] of [['#120F20',5,5],[color,2,3.5]]){
        g.strokeStyle=ink;g.lineWidth=w;g.beginPath();g.moveTo(0,-10);g.lineTo(9,6);g.lineTo(-9,6);g.closePath();g.stroke();
        dot(0,-10,r,ink);dot(9,6,r,ink);dot(-9,6,r,ink);
        icon('Diamond',w===5?4.5:3,ink);
      }
      g.restore();return;
    }
    const d=iconDef(shape)||iconDef('Circle');
    if(!d)return dot(0,0,size,color);
    if(!paths.has(d.name))paths.set(d.name,d.paths.map(p=>new Path2D(p)));
    const [x,y,w,h]=d.viewBox.split(/[ ,]+/).map(Number),k=2*size/Math.max(w,h);
    g.save();g.scale(k,k);g.translate(-x-w/2,-y-h/2);
    g.fillStyle=color;
    for(const path of paths.get(d.name))g.fill(path,'evenodd');
    g.restore();
  }
  // Generate the irregular room silhouettes once. Stroke only the outer edges
  // of the union so crossing paths never draw seams through rooms.
  const floor=new Path2D(),walls=new Path2D();
  function buildFloor(){
    const cells=new Set(),step=4;
    function room(x,y,w,h){
      for(let i=Math.floor((x-w)/step);i<=(x+w)/step;i++)
        for(let j=Math.floor((y-h)/step);j<=(y+h)/step;j++){
          const u=(i*step-x)/w,v=(j*step-y)/h;
          if(Math.abs(u)**3+Math.abs(v)**3<1+.1*Math.sin(i*5+j*17))cells.add(i+256*j);
        }
    }
    pos.forEach(([x,y],i)=>room(x,y+6,39+i%3*3,34+i%4*2));
    room(248,248,29,29);
    const points=[...pos,[248,248]];
    for(const [a,b] of [[0,1],[1,5],[4,5],[4,8],[1,2],[2,6],[6,7],[3,7],[5,16],[16,10],[16,9],[7,11],[11,15],[10,11],[14,15],[9,13],[8,12],[12,13],[10,14]]){
      const [x,y]=points[a],[xx,yy]=points[b];
      for(let i=0;i<=26;i++)room(x+(xx-x)*i/26,y+(yy-y)*i/26+6*Math.sin(i*.24),11,11);
    }
    for(const id of cells){
      const x=(id%256)*step,y=Math.floor(id/256)*step;
      floor.rect(x,y,step,step);
      for(const [n,dx,dy,ex,ey] of [[-1,0,0,0,4],[1,4,0,4,4],[-256,0,0,4,0],[256,0,4,4,4]])
        if(!cells.has(id+n)){walls.moveTo(x+dx,y+dy);walls.lineTo(x+ex,y+ey);}
    }
  }
  buildFloor();
  function draw(now){
    cancelAnimationFrame(anim);
    if(!model||activeTab!=='livecfg'||document.hidden)return;
    const {display:d,terrain:t}=model;
    const border=edge(t,Math.max(0,now-started));
    const ratio=Math.min(2,window.devicePixelRatio||1);
    if(canvas.width!==Math.round(side*ratio))canvas.width=canvas.height=Math.round(side*ratio);
    g.setTransform(ratio,0,0,ratio,0,0);
    g.clearRect(0,0,side,side);
    g.save();
    const fit=$('#cfgFit').checked,scale=fit?1:d.scaleMul/.5;
    g.translate(250+(fit?0:d.offX*.25),250+(fit?0:d.offY*.25));
    g.globalAlpha=d.radarMapOpacity;
    if(d.showTerrain){
      g.save();g.scale(scale,scale);g.translate(-250,-250);
      g.globalAlpha=t.interiorOpacity*d.radarMapOpacity;g.fillStyle=t.interiorColor;g.fill(floor);
      g.globalAlpha=t.edgeOpacity*d.radarMapOpacity;g.strokeStyle=border;g.lineWidth=1.8/scale;g.stroke(walls);g.restore();
    }
    const captions=$('#cfgLabels').checked;
    model.pins.forEach(({title,rule:r,kind,used},i)=>{
      if(kind!=='circle'&&(!r||r.hide))return;
      const pin=kind==='circle'?model.summoningCircle:kind==='checkpoint'?model.checkpoint:null;
      if(used&&!pin.keepAfterUse)return;
      let color=r?.color,shape=r?.shape,size=r?.size;
      if(pin){
        if(pin.shape!=='rule')shape=pin.shape;
        size=pin.size;
        if(pin.activeColor!=='rule')color=pin.activeColor;
        if(used)color=pin.usedColor==='contrast'?contrast(border,color):pin.usedColor;
      }else if(kind==='breach'&&r.name==='Breach'){
        size=Math.max(size,10);if(color.toUpperCase()==='#A64DFF')color='#E88CFF';
      }else if(['Abyss Crack','Essence'].includes(r.name))size=Math.max(8,size);
      g.save();g.translate((pos[i][0]-250)*scale,(pos[i][1]-250)*scale);
      g.globalAlpha*=(used||kind==='circle'?1:r.opacity);
      if(used&&kind==='checkpoint')icon(shape,size+1.5,'#07080A');
      icon(shape,size,color);
      const label=captions?title:used||kind==='circle'?'':r.label;
      if(label){
        g.font=d.mapFontSize+'px "Microsoft JhengHei",sans-serif';g.textAlign='center';
        g.lineWidth=3;g.strokeStyle='#0A1017';g.strokeText(label,0,size+d.mapFontSize+4,108);
        g.fillStyle=captions?'#F5EEDD':color;g.fillText(label,0,size+d.mapFontSize+4,108);
      }
      g.restore();
    });
    if(model.showPlayerBlip){dot(0,0,7,'#101928');dot(0,0,5,'#4DF2FF');}
    g.restore();
    if(t.outlinePreset===3&&d.showTerrain)anim=requestAnimationFrame(tick);
  }
  function tick(now){
    if(activeTab!=='livecfg'||document.hidden)return;
    if(now-last>=50){last=now;draw(now);}else anim=requestAnimationFrame(tick);
  }
  function refresh(){
    const id=++revision,file=cfgName,text=cfgArea.value;
    clearTimeout(timer);controller?.abort();
    if(!text.trim()){note.textContent='等待有效的 JSON';return;}
    timer=setTimeout(async()=>{
      try{
        controller=new AbortController();
        const r=await fetch('/api/live-config',{method:'POST',headers:{'Content-Type':'application/json; charset=utf-8','X-Radar-Editor':'1'},
          signal:controller.signal,body:JSON.stringify({file,text,action:'preview'})});
        const next=await r.json();
        if(id!==revision)return;
        if(!r.ok)throw Error(next.error||'無法預覽');
        model=next;
        if(!started)started=performance.now();
        note.textContent=cfgDirty?'草稿預覽 · 尚未套用':'示例地圖 · 非目前遊戲區域';
        const badges=$('#cfgBadges');badges.replaceChildren();
        if(file==='waystones'&&next.badges){
          badges.append('範例分數 ');
          for(const b of next.badges)badges.append(wsChip(b.badge,b.color));
        }
        draw(performance.now());
      }catch(err){if(id===revision)note.textContent='預覽暫停 · '+err.message;}
    },180);
  }
  for(const id of ['cfgLabels','cfgFit'])$('#'+id).onchange=()=>draw(performance.now());
  $('#cfgLight').onchange=e=>canvas.classList.toggle('day',e.target.checked);
  document.addEventListener('visibilitychange',()=>{if(!document.hidden)draw(performance.now());});
  return {refresh,redraw:()=>draw(performance.now()),reloadIcons(){
    paths.clear();
    draw(performance.now());
    if(activeTab==='livecfg')refresh();
  }};
})();
