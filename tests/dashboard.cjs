const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const read = name => fs.readFileSync('src/POE2Radar.Overlay/Web/' + name, 'utf8');
const source = read('DashboardLocalization.js');
const notes=vm.runInNewContext(read('ConfigNotes.js')+'\ncfgNotes');
const page = read('DashboardHtml.cs').replace('/*__CONFIG_NOTES__*/',()=>read('ConfigNotes.js')).replace('/*__LOCALIZATION__*/', () => source).replace('/*__MAP_PREVIEW__*/', () => read('MapPreview.js'));
for (const match of page.matchAll(/<script>([\s\S]*?)<\/script>/g)) new vm.Script(match[1]);

const dict = JSON.parse(read('DashboardTranslations.zh-TW.json'));
const translate = vm.runInNewContext(source.split('async function installTraditionalChinese')[0] + 'makeTranslator')(dict);
assert.equal(translate('Map · idle'), '一般地圖 · 待命');
assert.equal(translate('Map · $&'), '一般地圖 · $&');
assert.equal(translate('The original author released v0.20.13, newer than this custom build 0.20.2.9.'),
  '作者已發布新版本 v0.20.13，比目前的自訂版本 0.20.2.9 更新。');
assert.equal(translate('draw Arbitrary nav routes to selected landmarks'), null);
assert.equal(translate('普通物品'), null);
console.log('Dashboard scripts and zh-TW templates passed.');

// Test the actual embedded controls, including a drag, add/remove and the queued save snapshots.
const rainbow = page.slice(page.indexOf('function rainbowHex('), page.indexOf('function renderTerrain('));
const element = () => ({
  style:{setProperty(){}}, setAttribute(){}, replaceChildren(...nodes){this.children=nodes;},
  getBoundingClientRect:()=>({left:0,top:0,width:200,height:200}), setPointerCapture(){},
});
const nodes = Object.fromEntries(Array.from(page.matchAll(/id="(rb\w+)"/g), m=>[m[1], element()]));
const colors=['#78FAFF','#AC91FF','#FF99E7','#FF666E','#FFFF78','#58FFC2'];
const saved=[];
const editor=vm.runInNewContext(rainbow+';({renderPalette,rainbowHex,rainbowHsv,done:()=>terrainQueue})',{
  document:{createElement:element}, terrain:{rainbowColors:colors.slice()}, $:id=>nodes[id.slice(1)],
  saveSetting:async(key,value)=>{saved.push(value.rainbowColors);return {applied:[key]};},
});
for(const hex of [...colors,'#000000','#FFFFFF','#102F30']){
  const {h,s,v}=editor.rainbowHsv(hex);
  assert.equal(editor.rainbowHex(h,s,v),hex);
}
editor.renderPalette(colors,24);
assert.equal(nodes.rbColors.children.length,6);
nodes.rbColors.children[1].onclick();
nodes.rbWheel.onpointerdown({button:0,isPrimary:true,clientX:100,clientY:0});
nodes.rbWheel.onlostpointercapture();
assert.equal(nodes.rbHex.value,'#FF0000');
nodes.rbValue.value=50;
nodes.rbValue.oninput();
nodes.rbValue.onchange();
assert.equal(nodes.rbHex.value,'#800000');
nodes.rbAdd.onclick();
assert.equal(nodes.rbColors.children.length,7);
nodes.rbHex.value='abcdef';
nodes.rbHex.onchange();
assert.equal(nodes.rbHex.value,'#ABCDEF');
nodes.rbRemove.onclick();
assert.equal(nodes.rbColors.children.length,6);
nodes.rbReset.onclick();
editor.done().then(()=>{
  assert.equal(saved[0][1],'#FF0000');
  assert.equal(saved[1][1],'#800000');
  assert.equal(saved[3][6],'#ABCDEF');
  assert.deepEqual(saved.at(-1),colors);
  assert.equal(nodes.rbFailure.hidden,true);
  console.log('Rainbow palette controls and save order passed.');
});

const queryCode=page.slice(page.indexOf('function wsTerms('),page.indexOf('let wsConfig='));
const queries=vm.runInNewContext(queryCode+';wsQueries');
const profile={block:'額外火焰傷害\n額外冰冷傷害\n額外火焰傷害',warn:'額外閃電傷害',prefer:'怪群大小\n物品稀有度'};
assert.equal(queries(profile,false)[0],'"!額外火焰傷害|額外冰冷傷害"');
assert.equal(queries(profile,false)[1],'"!額外火焰傷害|額外冰冷傷害" "怪群大小|物品稀有度"');
assert.equal(queries(profile,true)[1],'"!額外火焰傷害|額外冰冷傷害" "怪群大小" "物品稀有度"');
assert.equal(queries({block:'a+b',prefer:''},false)[0],'"!a\\+b"');
assert.equal(queries({block:'bad"query',prefer:''},false),null);
assert.equal(queries({block:'',prefer:'Rare'},false)[1],'"Rare"');
console.log('Waystone search expressions passed.');
const scoreCopy=vm.runInNewContext(page.slice(page.indexOf('function wsScoreCopy('),page.indexOf('let wsParsed='))+';wsScoreCopy');
const scoring={weights:[1,.5,.45,.4,.03],adjust:{'時空鎖鏈':-2},colors:{0:'#CBD5E1',20:'#67C8FF',30:'#56E69B'}};
const stone='物品種類: 換界石\r\n換界石（階級 15）\r\n--------\r\n■ 物品稀有度: +14% (augmented)\n■ 怪群大小: +8%\n■ 怪物效能: +13%\n換界石掉落機率: +40%\n--------\n■■ 玩家正在持續被時空鎖鏈詛咒';
assert.deepEqual([...scoreCopy(stone,scoring)],[20,'#67C8FF']);
assert.equal(scoreCopy(stone+'\n未鑑定',scoring),null);
assert.equal(scoreCopy(stone+'\n怪群大小: +5%',scoring),null);
console.log('Waystone score preview passed.');

// Drive the F12 editor through the same buttons as a user, without a browser install.
(async function checkLiveEditor(){
  const fields = {};
  const $ = id => fields[id] ||= { value:'', classList:{toggle(){} } };
  $('#cfgFile').value='markers';
  const calls = [];
  const sandbox = { $, mapPreview:{refresh(){}}, window:{addEventListener(){}}, confirm:()=>false, wsConfig:null, wsDirty:false,
    fetch:async (url,opts)=>{
      assert.equal(url,'/api/live-config');
      assert.equal(opts.headers['X-Radar-Editor'],'1');
      const body=JSON.parse(opts.body); calls.push(body);
      return body.text==='broken'
        ? {ok:false,json:async()=>({error:'parse error'})}
        : {ok:true,json:async()=>({revision:2,text:body.text||body.file,backup:true})};
    }
  };
  const code=page.slice(page.indexOf('const cfgHelp='),page.indexOf("let activeTab='filters'"));
  const request=vm.runInNewContext(code+';cfgRequest',sandbox);
  await request('read');
  const field=$('#cfgText');
  assert.equal(field.value,'markers');
  field.value='broken';field.oninput();
  await $('#cfgSave').onclick();
  assert.equal($('#cfgState').textContent,'parse error');
  assert.equal(field.value,'broken');
  $('#cfgFile').value='terrain';
  await $('#cfgFile').onchange();
  assert.equal($('#cfgFile').value,'markers');
  field.value='valid';field.oninput();
  await $('#cfgCheck').onclick();
  assert.equal(calls.at(-1).action,'validate');
  await $('#cfgSave').onclick();
  assert.equal(calls.at(-1).revision,2);
  assert.equal(calls.at(-1).text,'valid');
  for(const name of ['markers','hotkeys','waystones','display','terrain','diagnostics']){
    assert.ok(page.includes('value="'+name+'"'));
    $('#cfgFile').value=name;await $('#cfgFile').onchange();
    assert.equal(field.value,name);
  }
  console.log('Live editor switching, validation, drafts and saves passed.');
})().catch(e=>{console.error(e);process.exitCode=1;});

(async()=>{
  const elements={},labels=[],calls=[];
  const $=id=>elements[id]??={checked:true};
  const noop=()=>{};
  const ctx=new Proxy({fillText:s=>labels.push(s)}, {get:(o,k)=>o[k]??noop});
  $('#cfgCanvas').getContext=()=>ctx;
  const rule={color:'#2288FF',opacity:1,size:6,shape:'MapPin',label:'Label'};
  const model={
    display:{showTerrain:true,radarMapOpacity:1,mapFontSize:12},
    terrain:{outlinePreset:0,edgeColor:'#99CCEE',edgeOpacity:1,interiorOpacity:.2},
    checkpoint:{size:7,shape:'rule',usedColor:'contrast',activeColor:'rule',keepAfterUse:true},
    summoningCircle:{size:10,shape:'Triad',activeColor:'#FCDE14',usedColor:'#CABBDD',keepAfterUse:true},
    pins:['checkpoint','checkpoint','circle','circle','breach','normal'].map((kind,i)=>
      ({kind,used:i===1||i===3,title:'p'+i,rule:kind==='circle'?null:rule}))
  };
  let run;
  const sandbox={ $,cfgNotes:notes,window:{},document:{addEventListener:noop},activeTab:'livecfg',cfgDirty:true,
    cfgName:'markers',cfgArea:{value:'draft'},cancelAnimationFrame:noop,performance,AbortController,
    Path2D:class{rect(){} moveTo(){} lineTo(){}},iconDef:name=>({name,paths:['M0 0'],viewBox:'0 0 24 24'}),
    clearTimeout:noop,setTimeout:fn=>{run=fn;},fetch:async(url,init)=>{
      const body=JSON.parse(init.body);calls.push(body.action);
      return body.text==='draft'?{ok:true,json:async()=>model}:{ok:false,json:async()=>({error:'bad JSON'})};
    }};
  $('#cfgBadges').replaceChildren=noop;
  const preview=vm.runInNewContext(read('MapPreview.js')+'\nmapPreview',sandbox);
  preview.refresh();await run();
  assert.deepEqual(labels,['p0','p1','p2','p3','p4','p5']);
  model.pins[5].rule={...rule,name:'Abyss Crack',shape:'Circle',size:2};
  const scales=[];
  ctx.scale=x=>scales.push(x);
  labels.length=0;model.checkpoint.keepAfterUse=false;preview.redraw();
  assert.equal(scales.at(-1),4/24,'Abyss markers honor size 2 in a 24-unit viewBox');
  assert.deepEqual(labels,['p0','p2','p3','p4','p5']);
  for(const [name,kind] of [['Breach','breach'],['Essence','normal']]){
    Object.assign(model.pins[5],{kind,rule:{...rule,name,size:2}});
    preview.redraw();
    assert.equal(scales.at(-1),4/24,name+' honors configured size');
  }
  sandbox.cfgArea.value='{';preview.refresh();await run();
  assert.match($('#cfgNote').textContent,/bad JSON/);
  assert.deepEqual(calls,['preview','preview']);
  console.log('Map preview, used markers and invalid drafts passed.');
})().catch(e=>{console.error(e);process.exitCode=1;});

for(const [file,data,labels] of [
  ['markers',{rules:['Ritual','Abyss Pit','Strongbox','Custom'].map(name=>({name,label:'http://site//中文',size:2}))},['祭坛','祭壇','深渊','深淵','保险箱','保險箱','Strongbox']],
  ['display',{showDecay:true},['夏乌拉','夏烏拉']],
  ['terrain',{outlinePreset:0},['轮廓','輪廓']],
  ['hotkeys',{bindings:{dashboardKey:123}},['打开设置','開啟設定']],
  ['waystones',{profiles:[{rules:'one\n//two'}]},['自定义评分','自訂評分']]
]){
  const raw=JSON.stringify(data,null,2);
  const shown=notes.show(file,raw);
  for(const name of labels)assert.ok(shown.includes(name),name);
  assert.equal(notes.strip(shown),raw);
  assert.equal(notes.show(file,shown),shown);
  assert.deepEqual(JSON.parse(notes.strip(shown.replace('"size": 2','"size": 4'))),
    JSON.parse(raw.replace('"size": 2','"size": 4')));
}
