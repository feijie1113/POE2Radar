const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const read = name => fs.readFileSync('src/POE2Radar.Overlay/Web/' + name, 'utf8');
const source = read('DashboardLocalization.js');
const page = read('DashboardHtml.cs').replace('/*__LOCALIZATION__*/', () => source);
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
