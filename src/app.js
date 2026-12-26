"use strict";
const $=s=>document.getElementById(s);
const glyphs={
info:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0 M12 11v5m0-9v.4',
planet:'M19 11a7 7 0 1 1-14 2 7 7 0 1 1 14-2 M5 10c-12 9 6 6 14 2 4-2 4-5 0-5',
refresh:'M20 5v6h-6 M4 19v-6h6 M20 11A8 8 0 0 0 5 8 M4 13a8 8 0 0 0 15 3',
all:'M3 5h18 M3 12h18 M3 19h18 M7 3v4 M16 10v4 M10 17v4',
mix:'M3 6h3c5 0 7 12 12 12h3m-3-3 3 3-3 3 M3 18h3q2 0 4-3m4-6q2-3 4-3h3m-3-3 3 3-3 3',
only:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0 M15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0',
back:'M20 12H4m7-7-7 7 7 7',lock:'M5 10h14v11H5z M8 10V7a4 4 0 1 1 8 0v3 M12 14v3',
bin:'M4 6h16M9 6V3h6v3 M6 6l1 15h10l1-15 M10 10v6 M14 10v6',

shield:'M12 3 4 6v5c0 5 4 8 8 10 4-2 8-5 8-10V6z M9 12l2 2 4-4',
globe:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0 M3 12h18 M12 3Q4 12 12 21Q20 12 12 3',
grid:'M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z',
min:'M5 12h14',close:'M6 6l12 12 M18 6 6 18', power:'M12 2v10 M6.2 5.5a9 9 0 1 0 11.6 0',
layers:'M2 7l10-5 10 5-10 5z M2 12l10 5 10-5 M2 17l10 5 10-5',
chev:'M7 10l5 5 5-5',right:'M9 6l6 6-6 6',arrow:'M3 12h17m-7-7 7 7-7 7',
wave:'M2 12h5l3-9 4 18 3-9h5',sliders:'M3 7h3m5 0h10 M3 17h10m5 0h3 M11 7a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0 M18 17a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0',
send:'M21 3 3 10.5l7 3.5 3.5 7z M21 3 10 14',dns:'M4 4h16v6H4z M4 14h16v6H4z M7 7h1 M7 17h1',
roblox:'M5.5 2 22 5.5 18.5 22 2 18.5z M10.5 9.5l4 1-1 4-4-1z',
spark:'M10 4q0 9-8 9 8 0 8 9 0-9 8-9-8 0-8-9z M19 2v6 M16 5h6',
external:'M7 17 18 6 M8 6h10v10',check:'M5 12l5 5 9-10',plus:'M4 12h16 M12 4v16',stop:'M6 6h12v12H6z'
};
const svg=k=>'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="'+glyphs[k]+'"/></svg>';
const ico=k=>'<i>'+svg(k)+'</i>';
document.querySelectorAll('[data-icon]').forEach(i=>i.innerHTML=svg(i.dataset.icon));
const send=(action,n=0,adapter=0,more={})=>window.chrome.webview.postMessage({action,n,adapter,...more});
const click=(id,fn)=>$(id).onclick=fn;
const esc=s=>String(s).replace(/[&<>"']/g,c=>'&#'+c.charCodeAt(0)+';');
let page='dpi',state,names=[],sites=[],adapters=[],flags={},timer,filter=0,results=[],progress=-1,previousUsage=null,waveTimer,historyStack=[],countriesKey='',nodeKey='',appKey='';
const titles={telegram:'TG WS Proxy',processes:'Выбор процессов',about:'О приложении',background:'Фон',doh:'Новый сервер',settings:'Настройки VPN',custom:'Мои конфигурации',themes:'Настройки',roblox:'Картинки Roblox',dns:'Смена DNS',tests:'Тест профилей'};
const countryNames=new Intl.DisplayNames('ru',{type:'region'});
const label=flag=>countryNames.of(flag)||flag;
const flagIcon=code=>'<img alt="" class="flag" src="data:image/svg+xml;base64,'+flags[code]+'">';
const duration=n=>new Date(Math.max(0,n)*1000).toISOString().slice(11,19);
const profile=i=>(names[i]||'—').replace(/^(\d+) /,'$1 · ');
const engine=()=>state.prefs.core?'Xray':'sing-box';
function notice(text){
 const t=$('toast');clearTimeout(timer);
 t.replaceChildren();t.insertAdjacentHTML('beforeend',ico('info'));t.append(document.createTextNode(text));
 t.hidden=false;t.classList.add('visible');
 if(!state?.prefs.motion)t.style.transition='none';else t.style.transition='';
 if(state?.prefs.motion)t.animate([{opacity:0,translate:'0 10px'},{opacity:1,translate:'0 0'}],{duration:280,easing:'ease-out'});
 timer=setTimeout(()=>t.classList.remove('visible'),4500)
}
function navigate(next,push=false,back=false){
 if(!state)return;
 if(next==='tools')next='themes';
 if(next==='tests'&&page!==next&&!state.busy){testMode='select';if(!results.length)chosen=new Set([state.prefs.profile])}
 if(push)historyStack.push(page);else if(!back)historyStack=[];
 if(page==='custom'&&next!==page)$('link').value='';
 if(page==='background')saveScene();
 closeMenus();dropdown(false);page=next;
 const tab=next==='tests'?'dpi':next==='vpn'?'vpn':next==='dpi'?'dpi':'tools';
 document.querySelectorAll('[data-tab]').forEach(b=>b.classList.toggle('selected',b.dataset.tab===tab));
 const section=next==='doh'?'dns':next==='processes'?'settings':['background','about'].includes(next)?'themes':next;
 document.querySelectorAll('[data-page]').forEach(b=>b.classList.toggle('current',b.dataset.page===section));
 document.querySelector('main').classList.toggle('split',tab==='tools');
 $('back').hidden=historyStack.length===0;
 $('home').hidden=!['dpi','vpn'].includes(next);$('tools').hidden=tab!=='tools';$('detail').hidden=!titles[next];
 $('home').classList.toggle('vpn',next==='vpn');
 $('dpiControls').hidden=next!=='dpi';$('vpnControls').hidden=next!=='vpn';
 $('title').textContent=titles[next]||'';
 $('detail').classList.toggle('wide',next==='tests');
 document.querySelectorAll('article').forEach(el=>{el.hidden=el.id!==next;el.scrollTop=0});
 const panel=$(!$('home').hidden?'home':'detail');
 if(state.prefs.motion)panel.animate([{opacity:.55,transform:'translateY(5px)'},{opacity:1,transform:'none'}],{duration:200,easing:'ease-out'});
 if(next==='dns'){network();send('network')}
 if(next==='tests')showTests();
 if(next==='processes')loadProcesses();
 if(next==='telegram')$('port').value=state.prefs.port;
 if(next==='background')buildSliders();
 if(next==='doh')dnsKind(kind);
 render()
}
function back(){
 if(document.querySelector('.menu.open')){closeMenus();return}
 if(!$('dropdown').hidden){dropdown(false);return}
 if(historyStack.length)navigate(historyStack.pop(),false,true)
}
function dropdown(open){
 if(open && (state.dpi||state.busy))return notice('Сначала остановите обход DPI.');
 $('home').classList.toggle('choosing',open);$('dropdown').hidden=!open;$('pick').setAttribute('aria-expanded',String(open));
 $('power').tabIndex=open?-1:0;
 if(open){filter=0;listProfiles(true)}
}
function segment(id,items,icons,fn){
 const el=$(id);el.style.setProperty('--num',items.length);
 items.forEach((name,i)=>{
  const b=document.createElement('button');b.innerHTML=(icons?ico(icons[i]):'')+name;b.onclick=()=>fn(i);el.append(b)
 })
}
function selectSegment(id,i){
 const el=$(id);el.style.setProperty('--sel',i);
 Array.from(el.children).forEach((b,j)=>{b.classList.toggle('selected',j===i);b.setAttribute('aria-pressed',String(j===i))})
}
function listProfiles(focus){
 selectSegment('filters',filter);
 const list=$('profiles');list.replaceChildren();
 names.forEach((name,i)=>{
  if(filter && Math.floor(i/10)+1!==filter)return;
  const [num,group,...title]=name.split(' ');
  const b=document.createElement('button');b.className='choice'+(state.prefs.profile===i?' selected':'');
  b.innerHTML='<span>'+esc(num)+'</span><em>'+esc(group)+'</em>'+esc(title.join(' '))+(i===state.prefs.profile?ico('check'):'');
  b.onclick=()=>{send('profile',i);dropdown(false)};list.append(b)
 });
 list.scrollTop=0;
 const active=list.querySelector('.selected');if(focus&&active)list.scrollTop=Math.max(0,active.offsetTop-180);
 list.classList.remove('enter');void list.offsetHeight;list.classList.add('enter');
}
function switchButton(id,before,after){
 $(id).innerHTML='<span class="before">'+before+ico('arrow')+'</span><span class="after">'+after+ico('stop')+'</span>'
}
function setAction(id,on){
 const b=$(id);b.classList.toggle('running',on);b.setAttribute('aria-label',b.children[on?1:0].textContent)
}
function renderCountries(){
 const key=state.flags.join(',');
 if(key!==countriesKey){
  countriesKey=key;$('countries').replaceChildren();$('countries').classList.toggle('compact',state.flags.length>3);
  state.flags.forEach((code,i)=>{
   const b=document.createElement('button');b.title=label(code)+' · '+(i+1);b.setAttribute('aria-label',b.title);
   b.innerHTML=flagIcon(code)+(state.flags.length<=3?esc(label(code)):'');
   b.onclick=()=>{
    if(state.vpn)return notice('Сначала отключите VPN.');
    if(state.busy||i===state.prefs.country)return;
    markCountry(i);send('country',i)
   };$('countries').append(b)
  })
 }
 markCountry(state.prefs.country)
}
function markCountry(index){
 Array.from($('countries').children).forEach((b,i)=>{
  b.classList.toggle('chosen',index===i);b.setAttribute('aria-pressed',String(index===i));b.disabled=state.vpn||state.busy==='vpn'
 })
}
function formatUsage(bytes){
 if(bytes===0)return '0 ГБ';
 const unit=bytes<1e6?1000:bytes<1e9?1e6:1e9;
 return (bytes/unit).toLocaleString('ru',{maximumFractionDigits:2})+({1000:' КБ',1000000:' МБ',1000000000:' ГБ'})[unit]
}
function meter(){
 const s=state;
 if(previousUsage!==null && s.used>previousUsage && s.vpn){
  $('vpnControls').classList.add('flowing');clearTimeout(waveTimer);waveTimer=setTimeout(()=>$('vpnControls').classList.remove('flowing'),2200)
 }
 if(!s.vpn)$('vpnControls').classList.remove('flowing');
 previousUsage=s.used;
 $('used').textContent=s.fault?'Счётчик недоступен':formatUsage(s.used)+' из 30 ГБ';
 $('fill').style.width=(s.used/s.limit*100)+'%';
 $('fill').parentNode.setAttribute('aria-valuenow',(s.used/s.limit*100).toFixed(3))
}
function render(){
 if(!state)return;
 const s=state,p=s.prefs,v=page==='vpn',active=v?s.vpn:s.dpi,pending=s.busy===(v?'vpn':'dpi')||(!v&&s.busy==='test');
 document.body.dataset.theme=p.theme;
 document.body.classList.toggle('still',!p.motion);
 $('home').classList.toggle('active',active);$('home').classList.toggle('pending',pending);
 $('status').textContent=pending?(s.busy==='test'?'Идёт проверка':active?'Отключение…':'Подключение…'):active?(v?'Подключено':'Обход включён'):'Отключено';
 $('subtitle').textContent=active?duration(v?s.vpnTime:s.dpiTime):v?engine()+'   ·   '+(p.apps.length?'Исключений: '+p.apps.length:'Все приложения'):'Выберите профиль и запустите обход DPI';
 $('power').title=active?'Отключить':v?'Подключить':'Запустить';
 $('profileName').textContent=profile(p.profile);
 setAction('start',s.dpi);setAction('connect',s.vpn);
 for(let id of ['start','power','connect','tg','rb','motion','test','pick'])$(id).disabled=!!s.busy;
 if(s.busy==='test')$('test').disabled=false;
 renderCountries();meter();
 $('tgLink').hidden=!s.tg;
 $('tgHint').textContent=s.tg?'127.0.0.1 · '+p.port:'Локальный прокси для Telegram';
 $('rbHint').textContent=s.rb?'Исправление включено':'Загрузка аватаров и превью';
 $('fixState').textContent=s.rb?'Включено':'Выключено';
 $('coreHint').textContent=engine()+' · Приложения в обход VPN';
 $('count').textContent='VLESS · '+s.flags.length+' из 10 профилей';
 for(let id of ['tg','rb','motion']){
  const on=id==='motion'?p.motion:s[id];$(id).classList.toggle('on',on);$(id).setAttribute('aria-pressed',String(on))
 }
 if(page==='settings')settings();
 if(page==='custom')custom();
 if(page==='dns')updateDNS();
 if(page==='themes')Array.from($('themesList').children).forEach((b,i)=>b.classList.toggle('chosen',i===p.theme));
 renderExtra()
}
function settings(){
 const p=state.prefs;selectSegment('cores',p.core);
 const key=JSON.stringify(p.apps);
 if(appKey!==key){
  appKey=key;$('apps').replaceChildren();
  p.apps.forEach((file,i)=>{
   const a=document.createElement('div');a.className='app';a.title=file;
   a.innerHTML='<span>'+esc(file.split('\\').pop())+'</span><button class="icon" title="Удалить">'+ico('close')+'</button>';
   a.querySelector('button').onclick=()=>send('removeApp',i);$('apps').append(a)
  })
 }
 $('settings').querySelectorAll('button:not(#manage)').forEach(b=>b.disabled=state.vpn||!!state.busy);
 $('vpnHint').textContent=state.vpn?'Отключите VPN, чтобы изменить настройки.':'30 ГБ на устройство. Сброс первого числа каждого месяца.'
}
function custom(){
 const key=state.flags.join(',');
 if(nodeKey!==key){
  nodeKey=key;$('nodes').replaceChildren();
  state.flags.forEach((code,i)=>{
   const row=document.createElement('div');row.className='app';
   row.innerHTML=flagIcon(code)+'<span>'+esc(label(code))+' · '+(i+1)+'</span>'+(i<3?'<small>Встроенный</small>':'<button class="icon" title="Удалить">'+ico('bin')+'</button>');
   if(i>=3)row.querySelector('button').onclick=()=>send('deleteNode',i);
   $('nodes').append(row)
  })
 }
 $('total').textContent=state.flags.length+' из 10';
 $('importBox').hidden=state.flags.length>=10;
 $('importHint').textContent=state.vpn?'Отключите VPN для изменения списка.':state.flags.length>=10?'Лимит достигнут. Удалите свой профиль, чтобы добавить новый.':state.busy==='import'?'Проверяем конфигурацию…':'';
 $('custom').querySelectorAll('button,input,select').forEach(b=>b.disabled=!!state.busy||state.vpn)
}
function record(m){
 const good=m.results.filter(x=>x>0);results.push({...m,ok:(m.https||[]).filter(x=>x>0).length,ms:good.length?Math.round(good.reduce((a,b)=>a+b,0)/good.length):Infinity});
 if(page==='tests')showTests()
}

switchButton('start','Запустить','Остановить');switchButton('connect','Подключить','Отключить');
segment('cores',['sing-box','Xray'],null,i=>send('core',i));
segment('filters',['Все','ALL','MIX','ONLY'],['grid','all','mix','only'],i=>{filter=i;listProfiles(false)});
['AMOLED','Серая','Светлая','Белая'].forEach((theme,i)=>{
 const b=document.createElement('button');b.innerHTML='<span class="swatch" data-theme="'+i+'">'+ico('power')+'</span>'+theme;
 b.onclick=()=>send('theme',i);$('themesList').append(b)
});
click('back',back);click('min',()=>send('min'));click('close',()=>send('close'));
document.querySelector('header').onmousedown=e=>{if(e.button===0&&!e.target.closest('button'))send('drag')};
document.querySelectorAll('[data-tab]').forEach(b=>b.onclick=()=>navigate(b.dataset.tab));
document.querySelectorAll('[data-page]').forEach(b=>b.onclick=()=>navigate(b.dataset.page));
document.addEventListener('keydown',e=>{if(e.key==='Escape')back()});
document.addEventListener('pointerdown',e=>{if(!$('dropdown').hidden&&!e.target.closest('#dpiControls'))dropdown(false)});
click('pick',()=>dropdown($('dropdown').hidden));
click('test',()=>state.vpn?notice('Сначала отключите VPN.'):navigate('tests',true));
click('configure',()=>navigate('settings',true));click('manage',()=>navigate('custom',true));
click('power',()=>send(page));click('start',()=>send('dpi'));click('connect',()=>send('vpn'));
click('tg',()=>send('tg'));click('tgLink',()=>send('openTG'));click('motion',()=>send('motion'));
click('rb',()=>send('roblox'));click('addApp',()=>navigate('processes',true));

$('link').oninput=()=>{
 const link=$('link').value;
 const frag=link.slice(link.indexOf('#')+1);
 try{
  const title=decodeURIComponent(frag);
  const match=title.match(/[\u{1F1E6}-\u{1F1FF}]{2}/u);
  const code=match?Array.from(match[0]).map(x=>String.fromCharCode(x.codePointAt(0)-127397)).join(''):Object.keys(flags).find(k=>title.toLowerCase().includes(label(k).toLowerCase()));
  if(flags[code])$('flag').value=code;
 }catch{}
};
click('import',()=>{
 if(!$('flag').value)return notice('Выберите страну для флага.');
 if(!/^vless:\/\//i.test($('link').value.trim()))return notice('Вставьте одну конфигурацию vless://');
 send('import',0,0,{link:$('link').value.trim(),flag:$('flag').value})
});
window.chrome.webview.addEventListener('message',({data:m})=>{
 switch(m.kind){
  case 'flags':
   flags=m.data;
   $('flag').add(new Option('Страна для флага',''));
   Object.keys(flags).sort((a,b)=>label(a).localeCompare(label(b),'ru')).forEach(k=>$('flag').add(new Option(label(k),k)));break;
  case 'init':names=m.names;sites=m.sites;break;
  case 'state':{
   const first=!state,light=!first&&state.busy===m.busy&&!m.busy&&state.vpn===m.vpn&&state.dpi===m.dpi&&state.tg===m.tg&&state.rb===m.rb&&state.flags.join()==m.flags.join()&&JSON.stringify(state.prefs)===JSON.stringify(m.prefs);
   state=m;
   if(first){chosen.add(m.prefs.profile);navigate('dpi')}
   else if(light){if(page==='vpn'&&m.vpn||page==='dpi'&&m.dpi)$('subtitle').textContent=duration(page==='vpn'?m.vpnTime:m.dpiTime);meter()}
   else render();break}
  case 'notice':notice(m.text);break;
  case 'network':{const id=adapters[adapter]?.id;adapters=m.adapters;adapter=adapters.findIndex(x=>x.id===id);if(page==='dns')network();break}
  case 'imported':$('link').value='';$('flag').value='';notice('Профиль добавлен и выбран.');break;
  case 'progress':progress=m.index;if(page==='tests')showTests();break;
  case 'result':record(m);break;
  case 'done':progress=-1;break;
  default:extraMessage(m)
 }
});
