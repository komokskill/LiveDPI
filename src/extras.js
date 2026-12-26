let testMode='select',testFilter=0,chosen=new Set(),procs=[],pickApps=new Set(),adapter=-1,provider=0,kind=0,pendingDNS=null;
const button=(text,handler,cls='')=>{
 const el=document.createElement('button');el.className=cls;el.textContent=text;el.onclick=handler;return el
};
const toggle=(id,on)=>{$(id).classList.toggle('on',on);$(id).setAttribute('aria-pressed',String(on))};
function renderExtra(){
 const p=state.prefs;
 $('bgHint').textContent=bgLabels[p.background];
 $('tgState').textContent=(state.tg?'Включён':'Отключён')+' · 127.0.0.1:'+p.port;
 toggle('fast',p.fast);
 for(const id of ['regenerate','fast','savePort','restart','flush','studio','player','saveDNS','probe','newDns','acceptApps']){
  if($(id))$(id).disabled=!!state.busy
 }
 if(page==='processes')processSummary();
 if(page==='tests')showTests();
 if(page==='dns')network();
 if(page==='background'&&!edited)buildSliders();
 if(!edited)syncScene(p);
}
function extraMessage(m){
 switch(m.kind){

  case 'processes':procs=m.items;pickApps.clear();showProcesses();break;
  case 'appsAdded':if(page==='processes')back();break;
  case 'dnsSaved':provider=m.index;if(page==='doh')back();network();break;
  case 'dnsResult':
   pendingDNS=null;notice((m.doh?'DoH · ':'DNS · ')+m.ip+(m.ms>0?'   —   '+m.ms+' мс':'   —   нет корректного ответа'));break
 }
}
$('about').querySelector('.brand').innerHTML=document.querySelector('header .brand').innerHTML;
click('showAbout',()=>navigate('about',true));click('github',()=>send('github'));
click('chooseBg',()=>navigate('background',true));
click('regenerate',()=>send('regenerate'));click('fast',()=>send('fast'));
click('savePort',()=>{const p=Number($('port').value);if(!Number.isInteger(p)||p<1024||p>65535)return notice('Порт должен быть от 1024 до 65535.');send('tgPort',p)});
click('flush',()=>send('flush'));click('studio',()=>send('restart',1));click('player',()=>send('restart',0));
function processSummary(){
 $('acceptApps').textContent=pickApps.size?'Добавить в исключения · '+pickApps.size:'Выберите процессы';
 $('acceptApps').disabled=!pickApps.size||!!state.busy||state.vpn
}
function loadProcesses(){
 procs=[];pickApps.clear();$('search').value='';$('processList').textContent='Ищем открытые приложения…';processSummary();send('processes')
}
function showProcesses(){
 const list=$('processList');list.replaceChildren();const term=$('search').value.toLowerCase().trim();
 const paths=state.prefs.apps.map(s=>s.toLowerCase());
 const fragment=document.createDocumentFragment();
 procs.forEach((p,i)=>{
  if(term && !p.exe.toLowerCase().includes(term)&&!String(p.pid).includes(term))return;
  const added=paths.includes(p.exe.toLowerCase());
  const b=button('',()=>{if(pickApps.has(i))pickApps.delete(i);else pickApps.add(i);b.classList.toggle('marked',pickApps.has(i));processSummary()},'option');
  b.disabled=added;b.title=p.exe;b.classList.toggle('marked',added||pickApps.has(i));
  b.innerHTML='<b class="tile">'+esc(p.name.slice(0,2).toUpperCase())+'</b><span>'+esc(p.name)+
   '<small>'+esc(p.exe)+'</small></span><small>'+(added?'Уже добавлен':p.count>1?p.count+' экз.':'PID '+p.pid)+'</small><b class="box">'+ico('check')+'</b>';
  fragment.append(b)
 });
 list.append(fragment);if(!list.childElementCount)list.textContent='Подходящих процессов нет.';
 processSummary()
}
$('search').oninput=showProcesses;click('reload',loadProcesses);click('acceptApps',()=>send('addApp',0,0,{ids:[...pickApps]}));
function closeMenus(){
 document.querySelectorAll('.menu.open').forEach(el=>{el.classList.remove('open');el.firstChild.setAttribute('aria-expanded','false')})
}
document.addEventListener('pointerdown',e=>{if(!e.target.closest('.menu'))closeMenus()});
function menu(id,options,selected,placeholder,onSelect){
 const el=$(id),key=JSON.stringify([options,selected]);
 if(el.dataset.key===key)return;
 el.dataset.key=key;el.classList.remove('open');el.replaceChildren();
 const current=options.find(x=>x.id===selected);
 function row(opt){return '<span>'+esc(opt.name)+'</span>'+(opt.detail?'<small>'+esc(opt.detail)+'</small>':'')}
 const top=button('',()=>{
  const was=el.classList.contains('open');closeMenus();if(was)return;
  el.classList.add('open');top.setAttribute('aria-expanded','true');
  panel.scrollTop=Math.max(0,(panel.querySelector('.selected')?.offsetTop||0)-50);
 });
 top.innerHTML=row(current||{name:placeholder})+ico('chev');top.setAttribute('aria-expanded','false');top.disabled=!options.length;
 const panel=document.createElement('div');panel.className='items list';
 options.forEach(opt=>{
  const b=button('',()=>{closeMenus();onSelect(opt.id)},opt.id===selected?'selected':'');b.innerHTML=row(opt)+(opt.id===selected?ico('check'):'');panel.append(b)
 });
 el.append(top,panel)
}
function network(){
 if(!state)return;
 if(adapter>=adapters.length)adapter=-1;
 const options=[['Cloudflare','1.1.1.1'],['Google','8.8.8.8'],['Quad9','9.9.9.9'],['Автоматически','DHCP'],['Исходные настройки','Восстановить']].map(([name,detail],id)=>({name,detail,id}));
 if(!adapters[adapter]?.restore){options.pop();if(provider===4)provider=0}
 state.prefs.resolvers.forEach((r,i)=>options.push({name:r.name,detail:(r.url?'DoH · ':'')+r.ip,id:i+5}));
 if(!options.find(o=>o.id===provider))provider=0;
 menu('nicMenu',adapters.map((a,i)=>({name:a.name,detail:a.dns,id:i})),adapter,'Выберите адаптер',n=>{adapter=n;network()});
 menu('dnsMenu',options,provider,'Выберите сервер',n=>{provider=n;network()});
 updateDNS()
}
function updateDNS(){
 const a=adapters[adapter],isDoH=!!state.prefs.resolvers[provider-5]?.url;
 $('actual').textContent=state.vpn?'Для применения отключите VPN.':a?'Сейчас · '+(a.dns||'Автоматически'):(adapters.length?'Выберите подключение для смены DNS':'Ищем активные подключения IPv4…');
 $('dnsNote').textContent=isDoH?'Windows зарегистрирует системный шаблон DoH для этого IP.':provider===3||provider===4?'Восстановление параметров адаптера':'Тест отправляет запрос A для example.com';
 $('apply').disabled=!a||state.vpn||!!state.busy;
 $('dnsTest').disabled=[3,4].includes(provider)||!!state.busy;
 $('forgetDNS').hidden=provider<5;
 $('dnsTest').textContent=state.busy==='dnsTest'?'Проверяем…':'Проверить'
}
function dnsKind(i){
 kind=i;selectSegment('dnsKinds',i);$('dohBox').hidden=!kind;
 $('dnsHelp').textContent=kind?'Укажите IP и HTTPS-адрес одного сервера. При применении Windows включит DoH без перехода на обычный DNS.':'Обычный DNS использует UDP на порту 53. Добавление сохранит адрес без изменения параметров сети.'
}
segment('dnsKinds',['Обычный DNS','DNS over HTTPS'],null,dnsKind);
click('apply',()=>send('dns',provider,adapter,{address:adapters[adapter]?.id}));
click('newDns',()=>{for(const id of ['dnsName','dnsIP','dnsURL'])$(id).value='';kind=0;navigate('doh',true)});
click('forgetDNS',()=>send('forgetDNS',provider));
click('dnsTest',()=>send('dnsTest',provider));
function inputResolver(action){
 if(kind&&!$('dnsURL').value.trim())return notice('Укажите HTTPS-адрес сервера.');
 send(action,-1,0,{title:$('dnsName').value.trim(),address:$('dnsIP').value.trim(),template:kind?$('dnsURL').value.trim():''})
}
click('probe',()=>inputResolver('dnsTest'));click('saveDNS',()=>inputResolver('saveDNS'));
function visibleTests(){return names.map((name,i)=>i).filter(i=>!testFilter||Math.floor(i/10)+1===testFilter)}
function checkSummary(){
 $('selectedCount').textContent='Выбрано '+chosen.size+' из '+names.length+'  ·  TCP и HTTPS';
 $('runTests').disabled=!chosen.size||!!state.busy
}
function checkList(){
 $('selectAll').textContent=testFilter?'Выбрать группу':'Выбрать все';
 selectSegment('testFilters',testFilter);const box=$('checkProfiles');box.replaceChildren();
 visibleTests().forEach(i=>{
  const b=button('',()=>{
   if(chosen.has(i))chosen.delete(i);else chosen.add(i);
   b.classList.toggle('marked',chosen.has(i));b.setAttribute('aria-pressed',String(chosen.has(i)));checkSummary()
  },'option');
  b.innerHTML='<small>'+String(i+1).padStart(2,'0')+'</small><span>'+esc(names[i].slice(3))+'</span><b class="box">'+ico('check')+'</b>';
  b.classList.toggle('marked',chosen.has(i));b.setAttribute('aria-pressed',String(chosen.has(i)));box.append(b)
 });
 checkSummary()
}
segment('testFilters',['Все','ALL','MIX','ONLY'],['grid','all','mix','only'],i=>{testFilter=i;checkList()});
click('selectAll',()=>{visibleTests().forEach(i=>chosen.add(i));checkList()});
click('selectNone',()=>{chosen.clear();checkList()});
click('runTests',()=>{
 if(!chosen.size||state.busy)return;
 testMode='results';results=[];progress=Math.min(...chosen);
 send('test',0,0,{ids:[...chosen]});showTests()
});
click('changeTests',()=>{testMode='select';showTests()});click('cancel',()=>send('cancel'));
function showTests(){
 const testing=state.busy==='test';if(testing)testMode='results';
 const select=testMode==='select';$('testSelection').hidden=!select;$('tested').hidden=select;
 if(select){checkList();return}
 $('cancel').hidden=!testing;$('changeTests').hidden=testing;
 const sorted=[...results].sort((a,b)=>b.ok-a.ok||a.ms-b.ms);
 $('testNote').textContent=testing&&progress>=0?'Проверяем '+profile(progress)+'  ·  '+results.length+' / '+chosen.size:'Готово · '+results.length+' из '+chosen.size;
 const list=$('results'),scroll=list.scrollTop;
 let html='<table><colgroup><col style="width:23%"><col span="6" style="width:9.5%"><col span="2" style="width:10%"></colgroup><thead><tr><th>Профиль</th>'+sites.map(x=>'<th>'+esc(x)+'</th>').join('')+'<th>TCP, мс</th><th>HTTPS</th></tr></thead><tbody>';
 for(const r of sorted){
   html+='<tr '+(!r.error&&!testing&&!state.dpi?'data-idx="'+r.index+'"':'')+'><td>'+esc(profile(r.index))+'</td>';
   if(r.error)html+='<td colspan="8">'+esc(r.error)+'</td>';
   else{
    r.results.forEach((t,i)=>{html+='<td class="'+(t<0?'miss':'')+'" title="'+(r.https[i]>0?'HTTPS доступен':'Ошибка HTTPS')+'">'+(t>0?t:'—')+(r.https[i]<0?' ×':'')+'</td>'});
    html+='<td><b>'+(isFinite(r.ms)?r.ms:'—')+'</b></td><td><span class="score">'+r.ok+' / '+sites.length+'</span></td>'
   }
   html+='</tr>'
 }
 list.innerHTML=html+(results.length?'':'<tr><td colspan="9">Ожидаем результаты проверки</td></tr>')+'</tbody></table>';
 list.scrollTop=scroll;list.querySelectorAll('[data-idx]').forEach(tr=>tr.onclick=()=>{send('profile',+tr.dataset.idx);navigate('dpi')})
}
