function preview(next){
 if(next==='notification'){state.prefs.theme=0;state.prefs.background=1;navigate('vpn');notice('Настройки сохранены.')}
 else if(next==='profiles'){navigate('dpi');dropdown(true)}
 else if(next==='choose'){navigate('tests')}
 else if(next==='tests'){
  testMode='results';chosen=new Set(Array.from({length:10},(_,i)=>i));
  for(let i=0;i<10;i++)record({index:i,results:[12+i,36,68,34,22,55],https:[1,1,1,1,1,i%2?1:-1]})
 }
 else if(next==='dns'){navigate('dns');setTimeout(()=>$('dnsMenu').firstChild.click(),230)}
 else if(next==='doh'){navigate('doh',true);dnsKind(1)}
 else if(next==='processes'){navigate('processes',true)}
 else if(next==='waves'||next==='planet'||next==='planetHome'||next==='white'){
  state.prefs.background=next==='waves'?2:3;
  state.prefs.theme=next==='white'?3:0;
  syncScene(state.prefs);navigate(next==='planet'?'background':'vpn')
 }else navigate(next);
 return [next,page,window.earthError||'',innerWidth,innerHeight]
}
