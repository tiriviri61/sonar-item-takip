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
  if (!fields.has(id)) fields.set(id, { isConnected: true, addEventListener() {}, querySelectorAll(){return []}, classList:{toggle(){}}, insertAdjacentHTML(){}, setAttribute(k,v){this[k]=v}, showModal(){this.open=true} });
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
  assert.match(field('#content').innerHTML,/Genie ve tamir/);
  assert.match(field('#content').innerHTML,/Tamir geçmişi/);
  assert.equal(field('#expenseDetail').hidden,true);
  costsOpen=true;renderCosts(current);
  assert.equal(field('#expenseDetail').hidden,false);
  assert.equal(field('#expenseToggle')['aria-expanded'],'true');
  assert.equal(current.costs.count,4);
  assert.equal(current.costs.observedSeconds,current.seconds);
  assert.equal(current.repairs[0].gap,null);
  assert.equal(current.repairs[1].gap,1271);
  assert.equal(repairDelay(1271),'21 dk 11 sn');
  assert.equal(repairDelay(null),'—');
  assert.ok(field('#expenseBody').innerHTML.includes('RPR / saat'));
  assert.ok(field('#expenseBody').innerHTML.includes('933.333 coin'));
  const fixture=dropValue([{price:300,qty:2},{price:null,qty:2},{price:900,qty:4,review:true}]);
  assert.deepEqual(fixture,{total:600,count:4,unpriced:2});
  const noHammer={costs:{...current.costs,source:'off',count:null,hammer:null,total:800,genie:800,observed:0,partial:true,interval:null}};
  const info=expenseSummary([noHammer,{costs:null}],fixture);
  assert.ok(info.line.includes('-200 coin'));
  assert.match(info.note,/2 adet fiyatsız/);
  assert.match(info.note,/1 oturumun gideri eksik/);
  assert.match(info.note,/Hammer gideri hesaba katılmadı/);
  assert.match(expenseBody(noHammer,info),/Tamir alanı/);
  assert.match(expenseSummary([{costs:null}],fixture).line,/kaydedilmemiş/);
  const manual={costs:{...current.costs,overrideCount:0,count:0,hammer:0,estimated:2}};
  assert.match(expenseBody(manual,expenseSummary([manual],fixture)),/0 kullanım · otomatik sayımın yerine/);
  assert.match(expenseBody(manual,expenseSummary([manual],fixture)),/2 tahmini tamir/);
  const form=new Map(Object.entries({characters:'2',freeMinutes:'25',geniePrice:'11.000.000',hammerPrice:'7000000',overrideCount:''}));
  assert.deepEqual(costInputs('r',form),{run:'r',characters:2,freeMinutes:25,geniePrice:11000000,hammerPrice:7000000,overrideCount:null});
  form.set('overrideCount','0');assert.equal(costInputs('r',form).overrideCount,0);
  for(const [key,val] of [['characters','9'],['geniePrice','11.00'],['freeMinutes','-1'],['hammerPrice','10000000000'],['overrideCount','100001'],['characters','']]){
    assert.throws(()=>costInputs('r',new Map([...form,[key,val]])));
  }
  demo=false;editCosts();
  assert.match(field('#form').innerHTML,/11.000.000/);
  assert.match(field('#form').innerHTML,/yeni oturumlar/);
  field('#dialog').open=false;demo=true;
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
  assert.match(field('#farmCards').innerHTML,/Gider sonrası drop değeri/);
  const expenses=first.runs.reduce((n,r)=>n+r.costs.total,0);
  assert.ok(field('#farmCards').innerHTML.includes(coins(first.total-expenses)));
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
  .then(()=>console.log('Offline panel: farm groups, item rates, prices, dates, reports, costs and repair history passed.'))
  .catch(e=>{console.error(e);process.exitCode=1;});
