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
