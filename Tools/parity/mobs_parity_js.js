// Real JS mob AI + turrets + bullets + crumble, seeded RNG. Dumps a trace for the C# port.
const fs=require('fs');const L=fs.readFileSync(__dirname+'/../../Assets/WebSource/index_game_logic.html.txt','utf8').split('\n');
const sl=(a,b)=>L.slice(a-1,b).join('\n');
const find=(re,from=0)=>{for(let i=from;i<L.length;i++)if(re.test(L[i]))return i+1;throw new Error('nf '+re);};
const l201=sl(201,201).replace(/sel=null,/,'').replace(/let orient='front',nwCol='#c99b5e';/,'');
const eBuild=find(/^  buildList\(\);\}/,842), sPH=find(/^const PH=/,1000), eTur=find(/^\/\/ round parts are many-sided/,1250)-1;
const src=[l201,sl(156,192),sl(797,797),sl(825,eBuild),sl(sPH,eTur)].join('\n').replace('rnd=Math.random','rnd=RNG');
function mulb(a){return function(){a|=0;a=a+0x6D2B79F5|0;let t=Math.imul(a^a>>>15,1|a);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296;}}
Math.hypot=(...a)=>{let s=0;for(const v of a)s+=v*v;return Math.sqrt(s);};
const code=`
const document={getElementById(){return {}}};const Image=class{};let buildList=()=>{},sel=null,orient='front',nwCol='#c99b5e',wType='standard',mouse=[0,0];
const CWl={cp:[0,12,-30]};const RNG=mulb(777);const pl={x:0.5,z:0.5};
${src}
return {pl,walls:()=>walls,addWall,addTurret,stepMobs,stepTurrets,collapse,doWake,physics,mobs:()=>mobs,turrets:()=>turrets,bullets:()=>bullets,debris:()=>debris};`;
const G=new Function('mulb',code)(mulb);
const out=[];const P=(...a)=>out.push(a.join(' '));const f6=v=>v.toFixed(6);
G.addWall(4,-3,3,1,3,'A',true);G.addWall(-6,4,1,3,3,'B',false);
G.addTurret(3,3);G.addTurret(-4,-4);
for(let f=0;f<2400;f++){
  const t=f/60;G.pl.x=0.5+Math.round(6*Math.cos(t*.3)*1e6)/1e6;G.pl.z=0.5+Math.round(5*Math.sin(t*.3)*1e6)/1e6; // player strolls a circle (rounded so both runtimes see identical inputs)
  const dt=1/60;G.collapse(dt);G.doWake();G.stepMobs(dt);G.stepTurrets(dt);G.physics(dt);
  if(f%30===0){const M=G.mobs();let sx=0,sz=0,hp=0;const st={};for(const m of M){sx+=m.x;sz+=m.z;hp+=m.hp;st[m.st]=(st[m.st]||0)+1;}
    const T=G.turrets();P('F',f,M.length,Object.keys(st).sort().map(k=>k+st[k]).join(','),f6(sx),f6(sz),f6(hp),G.bullets().length,G.debris().length,T.map(t=>f6(t.a)).join(','));}}
fs.writeFileSync(__dirname+'/mobs_js.txt',out.join('\n')+'\n');console.log('js lines',out.length);
