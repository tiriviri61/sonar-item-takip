// Optional test. Run with node tests/PanelTests.js, no browser or network needed.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const html = fs.readFileSync(path.join(__dirname, '../src/Panel.html'), 'utf8');
const script = html.split('<script>')[1].split('</script>')[0];
const fields = new Map();
function element(){
 const handlers=new Map();
 return {
  isConnected:true,dataset:{},children:[],
  addEventListener(k,fn){handlers.set(k,fn)},dispatch(k,e={}){handlers.get(k)?.(e)},
  querySelectorAll(){return []},classList:{toggle(){}},insertAdjacentHTML(){},setAttribute(k,v){this[k]=v},
  showModal(){this.open=true},appendChild(x){this.children.push(x)},replaceChildren(){this.children=[]},
  remove(){this.isConnected=false},contains(x){return this===x||this.children.includes(x)},matches(){return true}
 };
}
function field(id) {
  if (!fields.has(id)) fields.set(id,element());
  return fields.get(id);
}
const context = vm.createContext({
  document: {body:{dataset:{}},querySelector:field,createElement:element,addEventListener() {}},
  location: {protocol:'file:',hash:''}, assert, field
});
const test = `
(async () => {
  assert.equal(field('#notice').hidden, true);
  assert.equal(state.runs.length, 4);
  assert.equal(current.monster, 'Apostle');
  assert.equal(field('#quick').hidden,false);
  field('#quickButton').dispatch('focus');
  assert.equal(field('#quickTray').hidden,false);
  assert.equal(quickInfo.total,current.drops.length);
  assert.ok(field('#quickTotals').innerHTML.includes('Son drop'));
  field('#quickButton').dispatch('click');
  field('#quickButton').dispatch('click');
  assert.equal(field('#quickTray').hidden,true);
  assert.ok(itemImages.size>=36);
  assert.match(item('Priest Breaker (+1)'),/14061000\.png/);
  assert.match(item('Iron Bow +8'),/16841000\.png/);
  assert.ok(!item('Unknown item').includes('<img'));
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
  assert.equal(field('#quick').hidden,true);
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
  const party=(who,verb,name)=>({player:who,item:name,text:who+' '+verb+' '+name,price:1200,review:true,qty:0,at:Date.now()});
  const notices=['got','qot','aot','çıot','g0t'].map(v=>party('Nova',v,'Potion of Soul'));
  notices.push(party('Echo','got','Potion of Soul'),party('Nova','got','Magic Hammer'));
  const unrelated=[party('Nova','obtained','Gem'),party('Echo','aquired','Gem'),
   {...notices[0],text:'Nova got Gem'},{...notices[1],text:'[12:00] Nova got Potion of Soul'},
   {...notices[0],qty:3},{...notices[1],review:false}];
  const alerts=collectAlerts(new Map(),notices.concat(unrelated));
  const rosterHit={...party('SoIar','qot','Rainworm'),player:'Solar'};
  const rosterAlerts=collectAlerts(new Map(),[rosterHit,{...rosterHit,player:'Lunar'}]);
  assert.deepEqual([...rosterAlerts.values()].map(x=>x.player),['Solar']);
  assert.equal(alerts.size,3);
  assert.equal([...alerts.values()][0].notifications,5);
  assert.ok(alertSummary(alerts).includes('7 bildirim'));
  assert.ok(!alertSummary(alerts).includes('1.200'));
  const approved={...notices[0],qty:2,review:false};
  assert.deepEqual(dropValue([...notices,approved]),{total:2400,count:2,unpriced:0});
  current.drops=[...notices,approved];
  rows();assert.ok(field('#rows').innerHTML.includes('7 bildirim'));
  player='Nova';term='Soul';view=1;rows();
  assert.ok(field('#rows').innerHTML.includes('5 bildirim'));
  assert.ok(field('#rows').innerHTML.includes('2.400'));
  view=2;rows();
  assert.ok(!field('#rows').innerHTML.includes('Adetsiz bildirimler'));
  assert.ok(field('#rows').innerHTML.includes('5 satır'));
  player=term='';view=1;current.drops=notices;rows();
  assert.ok(!field('#rows').innerHTML.includes('Henüz kayıt yok'));
  const farmNotices={runs:[{id:'a',review:5,drops:notices.slice(0,5)},{id:'b',review:2,drops:notices.slice(5).concat(approved)}]};
  const summary=await farmAlerts(farmNotices,paintEpoch);
  assert.ok(summary.includes('7 bildirim'));
  assert.ok(summary.includes('Echo'));
  assert.ok(!summary.includes('2.400'));
  assert.equal(await farmAlerts({runs:[{id:'c',review:0,drops:[approved]}]},paintEpoch),'');
  const newer=[
   {...notices[0],alert:'fixed',text:'N0va qot P0tion',at:21000},
   {...notices[1],alert:'party',text:null,at:30000},
   {...notices[5],alert:null,at:2000},
   {...notices[5],player:'Unknown',item:'Noise',alert:'unclear',at:40000},
   {...notices[5],player:'Unknown',item:'Noise',alert:'repeat',at:50000},
   {...approved,item:'Abyss Gem',at:3000}
  ];
  const counted=collectAlerts(new Map(),newer);
  assert.equal(counted.size,2);
  assert.equal([...counted.values()][0].notifications,2);
  assert.deepEqual(dropValue(newer),{count:2,total:2400,unpriced:0});
  const snap=quickData(newer);
  assert.equal(snap.total,4);assert.equal(snap.characters,2);assert.equal(snap.last,30000);
  assert.equal(snap.items.get('potion of soul').count,3);
  assert.deepEqual(snap.items.get('potion of soul').players.get('nova').times,[21000,30000]);
  assert.ok(quickDetails(snap.items.get('potion of soul')).includes('Nova · 2 bildirim'));
  assert.ok(quickDetails(snap.items.get('potion of soul')).includes(clock(21000)));
  assert.ok(!quickDetails(quickData([{...approved,item:'<b>x',player:'<s>y'}]).items.get('<b>x')).includes('<s>'));
  current.drops=newer;view=0;rows();
  assert.ok(!field('#rows').innerHTML.includes('Noise'));
  assert.ok(field('#rows').innerHTML.includes('3 bildirim'));
  pricesView();assert.ok(!field('#rows').innerHTML.includes('Noise'));
  view=2;rows();
  assert.ok(field('#rows').innerHTML.includes('Olası tekrar'));
  assert.ok(field('#rows').innerHTML.includes('Belirsiz'));
  refreshQuick(current);
  field('#quickButton').dispatch('pointerenter',{pointerType:'mouse'});
  const gem=quickRows.get('abyss gem');
  quickList.dispatch('focusin',{target:{closest(){return gem}}});
  refreshQuick({...current,drops:[...newer,{...approved,item:'Apple',at:76000}]});
  assert.equal(quickRows.get('abyss gem'),gem);
  assert.equal(gem['aria-pressed'],'true');
  assert.equal(quickInfo.total,5);
  assert.equal(quickInfo.last,76000);
  assert.ok(field('#quickDetail').innerHTML.includes('Abyss Gem'));
  assert.deepEqual([...quickTabs.keys()],['','nova','echo']);
  assert.equal(quickTabs.get('')['aria-pressed'],'true');
  assert.equal(quickData(newer,[]).characters,2);
  const team={...current,roster:['Echo','Nova','Aurora','NOVA'],drops:newer};
  refreshQuick(null);refreshQuick(team);openQuick();
  assert.deepEqual([...quickTabs.keys()],['','echo','nova','aurora']);
  assert.equal(quickTabs.get('')['aria-label'],'Toplam · 4 bildirim');
  assert.equal(quickTabs.get('aurora')['aria-label'],'Aurora · 0 bildirim');
  const memberEvent=name=>({pointerType:'mouse',target:{closest(){return quickTabs.get(name)}}});
  quickMembers.dispatch('pointerover',memberEvent('echo'));
  assert.equal(quickInfo.total,1);
  assert.equal(quickInfo.last,2000);
  assert.equal(quickRows.size,1);
  assert.ok(!field('#quickDetail').innerHTML.includes('Nova'));
  assert.ok(field('#quickDetail').innerHTML.includes('Echo'));
  quickMembers.dispatch('focusin',memberEvent('nova'));
  assert.equal(quickRows.size,2);
  assert.equal(quickInfo.total,3);
  assert.equal(quickInfo.last,30000);
  assert.equal(quickTabs.get('nova')['aria-pressed'],'true');
  assert.ok(quickRows.get('abyss gem').innerHTML.includes('<img'));
  assert.ok(quickRows.get('potion of soul').innerHTML.includes(clock(30000)));
  const novaTab=quickTabs.get('nova'),soul=quickRows.get('potion of soul');
  refreshQuick({...team,drops:[...newer,{...approved,at:88000}]});
  assert.equal(quickTabs.get('nova'),novaTab);
  assert.equal(quickRows.get('potion of soul'),soul);
  assert.equal(quickInfo.total,4);
  assert.equal(quickTabs.get('')['aria-label'],'Toplam · 5 bildirim');
  quickMembers.dispatch('click',memberEvent('aurora'));
  assert.equal(quickInfo.total,0);
  assert.equal(quickRows.size,0);
  assert.ok(field('#quickDetail').innerHTML.includes('Henüz drop bildirimi yok'));
  quickMembers.dispatch('click',memberEvent(''));
  assert.equal(quickInfo.total,5);
  assert.equal(quickInfo.items.get('potion of soul').players.size,2);
  assert.equal(quickData(newer,['Echo']).total,1);
  assert.equal(quickData([],['Echo','Nova']).characters,2);
  refreshQuick(null);assert.equal(field('#quickTray').hidden,true);
  assert.equal(field('#quick').hidden,true);
})();`;
vm.runInContext(script + '\n' + test, context)
  .then(()=>console.log('Offline panel: farm groups, item rates, prices, reports, costs, party notifications and quick view passed.'))
  .catch(e=>{console.error(e);process.exitCode=1;});
