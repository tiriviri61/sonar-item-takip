// Optional test. Run with node tests/PanelTests.js, no browser or network needed.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const html = fs.readFileSync(path.join(__dirname, '../src/Panel.html'), 'utf8');
const script = html.split('<script>')[1].split('</script>')[0];
const fields = new Map();
function field(id) {
  if (!fields.has(id)) fields.set(id, { isConnected: true, addEventListener() {}, querySelectorAll(){return []}, classList:{toggle(){}}, insertAdjacentHTML(){} });
  return fields.get(id);
}
const context = vm.createContext({
  document: {body:{dataset:{}},querySelector:field, addEventListener() {}},
  location: {protocol:'file:',hash:''}, assert, field
});
const test = `
(async () => {
  assert.equal(field('#notice').hidden, true);
  assert.equal(state.runs.length, 4);
  assert.equal(current.monster, 'Apostle');
  assert.equal(itemImages.size, 11);
  assert.ok(current.drops.every(d=>itemImages.has(d.item.toLowerCase())));
  assert.ok(!item('unknown').includes('<img'));
  assert.match(field('#content').innerHTML,/Birikimli drop değeri/);
  assert.match(field('#content').innerHTML,/Karakter dağılımı/);
  sets(3);
  assert.equal(field('#title').textContent, 'Farmlar');
  assert.match(field('#farmCards').innerHTML,/Harpy/);
  assert.equal(farmData().length, 3);
  const first = farmData()[0];
  assert.equal(first.runs.length, 2);
  assert.equal(first.seconds, 8185);
  assert.equal(first.count, 35);
  assert.equal(first.total, first.runs.reduce((n,r)=>n+r.total,0));
  const list = await groupItems(first);
  assert.equal(list.reduce((n,i)=>n+i.qty,0),first.count);
  assert.equal(list.reduce((n,i)=>n+i.value,0),first.total);
  farmKey=first.id;
  farmCards();
  await Promise.resolve();
  assert.match(field('#farmCards').innerHTML,/2 oturum/);
  assert.match(field('#farm0').innerHTML,/Spell Stone/);
  assert.equal(farmId({monster:' IŞIK  ',location:'Lİnate     1'}),farmId({monster:'ışık',location:'linate 1'}));
  farmTerm='tekli';
  assert.equal(farmData()[0].ref.monster,'Troll');
  farmTerm='';
  const r=state.runs[3];
  r.seconds=720;r.total=0;r.unpriced=r.count;
  farmOrder='units';
  const best=farmData()[0];
  assert.equal(best.ref.monster,'Harpy');
  assert.equal(worthText(best),'Fiyat girilmedi');
  assert.equal(rateText(best),'');
  assert.equal(itemRate(best),num(r.count*5));
  farmOrder='rate';
  assert.equal(farmData().pop().ref.monster,'Harpy');
  farmOrder='latest';
  r.start=new Date(2000,0,1);
  farmRange=30;
  assert.equal(farmData().length,2);
  farmRange=0;
  assert.equal(farmData().length,3);
  sets(1);
  assert.ok(field('#content').innerHTML.includes('Apostle'));
  sets(2);
  assert.ok(field('#rows').innerHTML.includes('Spell Stone'));
  sets(0);
  assert.equal(field('#notice').hidden,true);
})();`;
vm.runInContext(script + '\n' + test, context)
  .then(()=>console.log('Offline panel: farm groups, item rates, prices, dates, reports and totals passed.'))
  .catch(e=>{console.error(e);process.exitCode=1;});
