'use strict';
const $ = s => document.querySelector(s);
const places=['星轨天文台','日光车间','雪山小屋','潮汐实验室','绯月古堡','浮空云殿'];
const times=['晨曦','白昼','暮色','夜晚'];
const skies=['晴光','飘雪','细雨','薄雾','流萤'];
const pet=$('#pet'), bubble=$('aside'), air=$('#air'), ctx=air.getContext('2d');
const layers=[...document.querySelectorAll('#world img')];
let outfit=2,manual=-1,scene='',side=0,request=0,sky=1,random=true,minutes=15,deadline=0,quote=-1,hide;
const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
const phase=h=>h<6||h>=19?3:h<9?0:h<17?1:2;
function save(){
 try{localStorage.setItem('dragon-v1',JSON.stringify([outfit,sky,random]))}catch{}
}
try{
 const a=JSON.parse(localStorage.getItem('dragon-v1'));
 if(a&&quotes[a[0]]&&skies[a[1]])[outfit,sky,random]=a;
}catch{}
function tick(){
 const d=new Date(),part=manual<0?phase(d.getHours()):manual;
 $('time').textContent=[d.getHours(),d.getMinutes()].map(x=>String(x).padStart(2,'0')).join(':');
 $('#date').textContent=(d.getMonth()+1)+' 月 '+d.getDate()+' 日　星期'+'日一二三四五六'[d.getDay()];
 const key=places[outfit]+'-'+times[part];
 if(key!==scene){
  scene=key;
  const token=++request, img=new Image();
  img.onload=()=>{
   if(token!==request)return;
   const next=layers[side^1];
   const first=!document.body.dataset.scene;
   if(first)next.style.transition='none';
   next.src=img.src;next.className='on';layers[side].className='';side^=1;
   if(first)requestAnimationFrame(()=>requestAnimationFrame(()=>next.style.transition=''));
   spot=spots[outfit][part];align();
   document.body.dataset.scene=key;
  };
  img.onerror=()=>{if(token===request)scene=''};
  img.src='四时/'+key+'.png';
 }
 if(random&&Date.now()>=deadline)weather((sky+1+Math.floor(Math.random()*(skies.length-1)))%skies.length,true);
 $('#forecast').textContent=places[outfit]+'　·　'+skies[sky]+(random?'  ↻':'');
}
function weather(n,auto){
 if(n!==sky){oldSky=sky;changed=performance.now()}
 random=auto;sky=n;deadline=Date.now()+60000*minutes;save();
}
function switchRole(n){outfit=n;quote=-1;save();tick()}
// Native 1672 x 941 art coordinates, in the order dawn, day, dusk, night.
const spots=[
 [[1130,267,440,540],[1090,210,440,510],[1130,245,440,610],[1100,330,500,445]],
 [[1130,195,450,660],[1080,217,430,565],[1100,175,460,655],[1100,240,450,570]],
 [[1130,235,460,565],[1120,255,455,610],[1135,221,450,590],[1130,265,445,545]],
 [[1120,242,450,575],[1150,175,420,590],[1120,247,435,625],[1130,215,445,615]],
 [[1120,200,450,625],[1100,180,450,585],[1120,202,445,660],[1140,185,445,640]],
 [[1120,225,465,605],[1090,225,490,550],[1080,182,515,640],[1100,192,505,650]]
];
let spot=spots[outfit][phase(new Date().getHours())];
function align(){
 const [x,y,width,height]=spot;
 const scale=Math.max(innerWidth/1672,innerHeight/941),focus=innerWidth/innerHeight<1.2?.83:.70;
 document.documentElement.style.setProperty('--focus',focus*100+'%');
 Object.assign(pet.style,{left:(x*scale+(innerWidth-1672*scale)*focus)+'px',top:(y*scale+(innerHeight-941*scale)*.5)+'px',width:width*scale+'px',height:height*scale+'px'});
 const r=pet.getBoundingClientRect(), bw=bubble.offsetWidth,bh=bubble.offsetHeight;
 const wide=r.left>bw+28;
 bubble.style.left=clamp(wide?r.left-bw-10:r.left+(r.width-bw)/2,6,innerWidth-bw-6)+'px';
 bubble.style.top=clamp(wide?r.top+r.height*.42-bh/2:r.top-bh-8,6,innerHeight-bh-10)+'px';
}
function say(line){
 if(!line){
  const lines=quotes[outfit].slice(1);
  quote=(quote+1+Math.floor(Math.random()*(lines.length-1)))%lines.length;
  line=lines[quote];
 }
 $('aside p').textContent=line;
 bubble.hidden=false;align();clearTimeout(hide);
 hide=setTimeout(()=>bubble.hidden=true,10000);
}
pet.onclick=()=>say();
document.addEventListener('click',e=>{
 if(!pet.contains(e.target)&&!bubble.contains(e.target)&&!e.target.closest('#forecast'))bubble.hidden=true;
});
$('#change').onclick=()=>{switchRole((outfit+1)%6);say()};
$('#talk').onclick=()=>say();
$('#weather').onclick=$('#forecast').onclick=()=>{weather((sky+1)%skies.length,false);tick();say('已固定为「'+skies[sky]+'」')};
$('#random').onclick=()=>{weather((sky+1+Math.floor(Math.random()*4))%5,true);tick();say('每 '+minutes+' 分钟随机换一次天气')};
const points=Array.from({length:340},()=>[Math.random(),Math.random(),.25+.75*Math.random(),Math.random()*Math.PI*2]);
let w,h,oldSky=sky,changed=-Infinity,last=0,paused=false,fps=30,frame=0;
function resize(){
 w=innerWidth;h=innerHeight;
 const scale=Math.min(1,1920/w);
 air.width=Math.round(w*scale);air.height=Math.round(h*scale);ctx.setTransform(scale,0,0,scale,0,0);align();
}
function glow(x,y,r,c){
 const g=ctx.createRadialGradient(x,y,0,x,y,r);
 g.addColorStop(0,c);g.addColorStop(1,'rgba(255,255,255,0)');
 ctx.fillStyle=g;ctx.fillRect(x-r,y-r,2*r,2*r);
}
function drawSky(n,t,weight){
 if(weight<=0)return;
 ctx.save();ctx.globalAlpha=weight;
 if(n===0){
  glow(w*.26,h*.1,w*.45,'rgba(255,221,145,.19)');
 }else if(n===3){
  for(let j=0;j<6;j++)glow(w*(.5+.55*Math.sin(t*.035+j)),h*(.65+.13*Math.cos(t*.052+j*5)),w*.45,'rgba(225,240,255,.24)');
 }else if(n===2){
  ctx.fillStyle='rgba(26,56,99,.18)';ctx.fillRect(0,0,w,h);
 }
 const count=[40,165,330,0,42][n];
 for(let i=0;i<count;i++){
  const [u,v,s,p]=points[i],drift=Math.sin(t*.7+p)*16*s;
  let x=u*w,y=v*h;
  if(n===2){
   const fall=(v+t*(.52+s*.68))%1;
   y=fall*(h+28)-14;x=(x-y*.15+w)%w;
   ctx.strokeStyle='rgba(221,240,255,'+(.18+.4*s)+')';ctx.lineWidth=s*1.35;
   ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(x-3*s,y+20*s);ctx.stroke();
   if(fall>.87){
    const k=(fall-.87)/.13;
    ctx.globalAlpha=weight*(1-k)*.55;ctx.beginPath();ctx.ellipse((u*w-h*.15+w)%w,h*(.8+v*.2),12*k,3*k,0,0,Math.PI*2);ctx.stroke();ctx.globalAlpha=weight;
   }
  }else if(n===1){
   y=((v+t*(.027+.065*s))%1)*(h+16)-8;x=(x+t*15*s+drift+40*Math.sin(t*.21+p)+w)%w;
   ctx.fillStyle='rgba(255,255,255,'+(.22+s*.7)+')';ctx.beginPath();ctx.arc(x,y,s*s*3+.45,0,Math.PI*2);ctx.fill();
  }else{
   x+=drift*2;y+=25*Math.cos(t*.37+p);ctx.globalAlpha=weight*(.5+.47*Math.sin(t*(1+s)+p));
   if(n===4)glow(x,y,16*s,'rgba(255,222,104,.88)');
   ctx.fillStyle=n===4?'#fff6a9':'#fffbe7';ctx.beginPath();ctx.arc(x,y,2*s,0,Math.PI*2);ctx.fill();
  }
 }
 ctx.restore();
}
function paint(now){
 frame=0;if(paused||document.hidden)return;
 if(now-last>=1000/fps-1){
  last=now;const k=Math.min(1,(now-changed)/2400);
  ctx.clearRect(0,0,w,h);drawSky(oldSky,now/1000,1-k);drawSky(sky,now/1000,k);
 }
 frame=requestAnimationFrame(paint);
}
function resume(){if(!paused&&!document.hidden&&!frame){tick();frame=requestAnimationFrame(paint)}}
window.wallpaperPropertyListener={
 applyGeneralProperties(p){if(p.fps)fps=clamp(Number(p.fps),1,30)},
 applyUserProperties(p){
  if(p.interval)minutes=clamp(+p.interval.value,1,120);
  if(p.costume&&+p.costume.value>=0)switchRole(+p.costume.value);
  if(p.hour)manual=+p.hour.value;
  if(p.clock)$('#clock').hidden=!p.clock.value;
  if(p.pet){pet.hidden=!p.pet.value;bubble.hidden=true}
  if(p.weather){let n=+p.weather.value;weather(n<0?sky:n,n<0)}
  if(p.interval)deadline=Date.now()+60000*minutes;
  tick();
 }
};
window.wallpaperPlaybackListener={onPausedChanged(v){paused=v;resume()}};
window.wallpaperPropertyListener.setPaused=v=>{paused=v;resume()};
window.addEventListener('resize',resize);
document.addEventListener('visibilitychange',resume);
deadline=Date.now()+60000*minutes;
resize();resume();setInterval(()=>{if(!paused&&!document.hidden)tick()},1000);

