const bgLabels=['Без фона','Кометы','Волны','Земля'];
const keys=['background','stars','starSize','speed','waves','amplitude','waveSize','globe'];
const defaults=[1,142,100,100,12,60,12,100];
let config=[...defaults],edited=false,saveLater,requested=false,earth=null,frame=0,last=0,sceneTime=0;
const canvas=$('stars'),ctx=canvas.getContext('2d',{alpha:true}),planet=$('planet');
let w,h,dpr;
const particles=Array.from({length:260},()=>({a:Math.random()*Math.PI*2,r:Math.sqrt(Math.random()),v:.058+Math.random()*.09,b:Math.random()*.64+.36}));
function resize(){
 dpr=Math.min(1.6,devicePixelRatio);w=innerWidth;h=innerHeight;
 canvas.width=w*dpr;canvas.height=h*dpr;canvas.style.width=w+'px';canvas.style.height=h+'px';ctx.setTransform(dpr,0,0,dpr,0,0);
 planet.width=w*dpr;planet.height=h*dpr;last=0
}
resize();window.onresize=resize;
function syncScene(p){
 config=keys.map(k=>p[k]);refreshScene()
}
function refreshScene(){
 document.body.dataset.scene=config[0];planet.hidden=config[0]!==3;
 if(config[0]===3&&!requested){requested=true;initEarth()}
 last=0;
 if(!frame)frame=requestAnimationFrame(draw)
}
function sceneEdit(){
 edited=true;refreshScene();clearTimeout(saveLater);saveLater=setTimeout(saveScene,350)
}
function saveScene(){
 if(!edited)return;
 clearTimeout(saveLater);
 if(state.busy){saveLater=setTimeout(saveScene,300);return}
 send('visual',0,0,{ids:config});edited=false
}
segment('bgKinds',bgLabels,null,i=>{config[0]=i;sceneEdit();buildSliders()});
const limits=[null,['Количество комет',20,260],['Размер комет',40,220,'%'],['Скорость',10,220,'%'],['Количество волн',2,32],['Высота волны',10,140,' пкс'],['Толщина линий',5,35],['Размер Земли',55,155,'%']];
function buildSliders(){
 const kind=config[0];selectSegment('bgKinds',kind);
 const list=$('sliders');
 if(list.dataset.cfg===config.join())return;
 list.dataset.cfg=config.join();list.replaceChildren();
 for(const k of [[],[1,2,3],[4,5,6,3],[7,3]][kind]){
  const [name,lo,hi,unit]=limits[k],label=document.createElement('label');
  label.innerHTML=name+'<output></output><input type="range" min="'+lo+'" max="'+hi+'" value="'+config[k]+'">';
  const input=label.lastChild,output=label.querySelector('output');
  function paint(){output.textContent=k===6?(config[k]/10).toFixed(1)+' пкс':config[k]+(unit||'');input.style.setProperty('--percent',((config[k]-lo)/(hi-lo)*100)+'%')}
  input.oninput=()=>{config[k]=+input.value;paint();sceneEdit();list.dataset.cfg=config.join()};
  paint();list.append(label)
 }
 $('bgInfo').textContent=!kind?'Фон выключен. Цвет окна зависит от темы.':!state.prefs.motion?'Включите анимации в настройках, чтобы фон двигался.':kind===3?'Вращающийся глобус с рельефом, атмосферой и облаками.':'Изменения видны сразу. Скорость общая для всех фонов.';
 $('resetBg').hidden=!kind
}
click('resetBg',()=>{config=[config[0],...defaults.slice(1)];sceneEdit();buildSliders()});
function comets(dt,ink){
 const limit=config[0]===3?60:config[1];
 ctx.fillStyle=ink;
 for(let j=0;j<limit;j++){
  const star=particles[j];
  star.r+=star.v*dt*(.4+star.r);
  if(star.r>1.16){star.a=Math.random()*Math.PI*2;star.r=.16+Math.random()*.29}
  const dx=Math.cos(star.a)*w*.6,dy=Math.sin(star.a)*h*.73;
  const x=w/2+dx*star.r,y=h*.38+dy*star.r;
  if(x<0||y<0||x>w||y>h)continue;
  const size=(.82+star.v*10)*star.r*(config[0]===3?.6:config[2]*.01);
  const opacity=Math.min(1,Math.max(0,(star.r-.18)*1.75))*star.b;
  ctx.globalAlpha=opacity;ctx.beginPath();ctx.arc(x,y,Math.max(.5,size),0,Math.PI*2);ctx.fill();
  if(size>.82&&config[0]===1){
   const tx=x-dx*star.v*.18*star.r,ty=y-dy*star.v*.18*star.r;
   const stroke=ctx.createLinearGradient(x,y,tx,ty);stroke.addColorStop(0,ink);stroke.addColorStop(1,ink+'0');
   ctx.globalAlpha=opacity*.75;ctx.strokeStyle=stroke;ctx.lineWidth=size*1.17;ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(tx,ty);ctx.stroke()
  }
 }
}
function waves(t,ink){
 ctx.lineWidth=config[6]/10;
 const fade=ctx.createLinearGradient(0,0,w,0);
 for(const [x,a] of [[0,'c'],[.25,'7'],[.4,'1'],[.6,'1'],[.75,'7'],[1,'c']])fade.addColorStop(x,ink+a);
 ctx.strokeStyle=fade;
 for(let j=0;j<config[4];j++){
  const f=j/(config[4]-1),phase=t*.54+f*2.7;
  ctx.globalAlpha=.16+.62*Math.sin(Math.PI*f);ctx.beginPath();
  for(let x=0;x<w+6;x+=5){
   const u=x/w,y=h*(.51+(.5-f)*.19)+config[5]*(Math.sin(u*7.7+phase)*1.24+.52*Math.sin(u*12.3-t*.49+f*3.1)+.46*Math.cos(u*6+t*.36-f*2.4));
   if(!x)ctx.moveTo(x,y);else ctx.lineTo(x,y)
  }
  ctx.stroke()
 }
}
// Ray/sphere intersection in the fragment shader keeps the silhouette smooth at every size.
const vertex='attribute vec2 p;void main(){gl_Position=vec4(p,0.,1.);}';
const fragment=`
precision highp float;
uniform vec2 res;
uniform float t,scale;
uniform sampler2D day,clouds,water;
vec2 uv(vec3 n){
 return vec2(0.535+atan(n.x,n.z)/6.2831853+t*.006,.5-asin(clamp(n.y,-1.,1.))/3.14159265);
}
void main(){
 vec2 d=(gl_FragCoord.xy-res*vec2(1.015,.405))/(res.y*.51*scale);
 float r=length(d);
 if(r>1.16){gl_FragColor=vec4(0.);return;}
 vec3 blue=vec3(.22,.6,1.);
 if(r>1.){gl_FragColor=vec4(blue,exp(-42.*(r-1.))*.39*clamp(.65-d.x*.13+d.y*.33,.1,1.));return;}
 vec3 n=vec3(d,sqrt(max(0.,1.-r*r)));
 vec3 axis=normalize(vec3(n.x*.932-n.y*.362,n.x*.362+n.y*.932,n.z));
 axis=vec3(axis.x,.9659*axis.y+.2588*axis.z,.9659*axis.z-.2588*axis.y);
 vec2 p=uv(axis);
 vec3 light=normalize(vec3(-.82,.52,-.17));
 vec3 base=texture2D(day,p).rgb;
 float ocean=texture2D(water,p).r;
 float shadow=texture2D(clouds,p+vec2(.001+t*.0009,-.002)).a;
 float cloud=texture2D(clouds,p+vec2(t*.0009,0.)).a;
 float lit=dot(n,light);
 float high=pow(max(0.,dot(n,normalize(light+vec3(0.,0.,1.)))),40.);
 float rim=pow(1.-n.z,3.);
 vec3 col=mix(base*(1.-shadow*.35),vec3(1.),min(1.,cloud*1.35));
 col*=.045+1.04*pow(max(lit,0.),.72);
 col+=vec3(.65,.85,1.)*high*ocean*(1.-cloud)*.42;
 col+=blue*rim*(.17+.77*smoothstep(-.45,.64,lit));
 col+=vec3(.08,.27,.68)*pow(1.-n.z,1.6)*max(lit,0.)*.6;
 gl_FragColor=vec4(col,1.);
}`;
async function initEarth(){
 try{
 const gl=planet.getContext('webgl',{alpha:true,antialias:false,premultipliedAlpha:false,preserveDrawingBuffer:true});
 if(!gl)throw Error('WebGL');
 const program=gl.createProgram();
 function shader(kind,source){
  const sh=gl.createShader(kind);gl.shaderSource(sh,source);gl.compileShader(sh);
  if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh));
  gl.attachShader(program,sh)
 }
 shader(gl.VERTEX_SHADER,vertex);shader(gl.FRAGMENT_SHADER,fragment);
 gl.linkProgram(program);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error('shader');
 gl.useProgram(program);
 gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
 gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,3,-1,-1,3]),gl.STATIC_DRAW);
 const a=gl.getAttribLocation(program,'p');gl.enableVertexAttribArray(a);gl.vertexAttribPointer(a,2,gl.FLOAT,false,0,0);
 const loc=name=>gl.getUniformLocation(program,name);
 await Promise.all(['day','clouds','water'].map(async(name,i)=>{
  const image=new Image();image.crossOrigin='anonymous';image.src='https://assets.livedpi.invalid/'+name;await image.decode();
  gl.activeTexture(gl.TEXTURE0+i);gl.bindTexture(gl.TEXTURE_2D,gl.createTexture());gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.REPEAT);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  gl.generateMipmap(gl.TEXTURE_2D);gl.uniform1i(loc(name),i)
 }));
 const res=loc('res'),tim=loc('t'),scale=loc('scale');
 earth=()=>{gl.viewport(0,0,planet.width,planet.height);gl.uniform2f(res,planet.width,planet.height);gl.uniform1f(tim,sceneTime);gl.uniform1f(scale,config[7]/100);gl.drawArrays(gl.TRIANGLES,0,3)};
 refreshScene()
 }catch(e){window.earthError=e.message;notice('Не удалось отобразить Землю. Проверьте WebGL в WebView2.')}
}
function draw(time){
 frame=0;if(!state||document.hidden)return;
 const moving=state.prefs.motion&&config[0]!==0;
 if(moving)frame=requestAnimationFrame(draw);
 if(last&&time-last<(config[0]===3?30:16))return;
 const dt=last?Math.min(.06,(time-last)/1000)*config[3]/100:0;last=time;
 sceneTime+=dt;ctx.clearRect(0,0,w,h);
 const ink=state.prefs.theme>=2?'#000':'#fff';
 canvas.style.opacity=page==='dpi'||page==='vpn'?'1':'.32';
 if(config[0]===2)waves(sceneTime,ink);
 if(config[0]===1||config[0]===3)comets(config[0]===3?0:dt,ink);
 if(config[0]===3&&earth)earth();
}
document.addEventListener('visibilitychange',refreshScene);
send('ready');
