// Runs the REAL crumble/debris JS from the preview (seeded RNG, plain sqrt hypot) and dumps a trace for the C# port to match.
const fs=require('fs');const L=fs.readFileSync(__dirname+'/../../Assets/WebSource/index_game_logic.html.txt','utf8').split('\n');
const sl=(a,b)=>L.slice(a-1,b).join('\n');
const find=(re,from=0)=>{for(let i=from;i<L.length;i++)if(re.test(L[i]))return i+1;throw new Error('nf '+re);};
const l201=sl(201,201).replace(/sel=null,/,'').replace(/let orient='front',nwCol='#c99b5e';/,'');
const eBuild=find(/^  buildList\(\);\}/,842), ePhys=find(/^function physics/,1100)+1, sPH=find(/^const PH=/,1000);
const src=[l201,sl(156,192),sl(797,797),sl(825,eBuild),sl(sPH,ePhys)].join('\n').replace('rnd=Math.random','rnd=RNG');
function mulb(a){return function(){a|=0;a=a+0x6D2B79F5|0;let t=Math.imul(a^a>>>15,1|a);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296;}}
Math.hypot=(...a)=>{let s=0;for(const v of a)s+=v*v;return Math.sqrt(s);};
const code=`
const document={getElementById(){return {}}};let buildList=()=>{},sel=null,orient='front',nwCol='#c99b5e',wType='standard',mouse=[0,0];
const CWl={cp:[0,12,-30]};const RNG=mulb(12345);
${src}
return {walls:()=>walls,addWall,setW:t=>{wType=t},strike,collapse,doWake,physics,all,debris:()=>debris,PH};`;
const G=new Function('mulb',code)(mulb);
const out=[];const P=(...a)=>out.push(a.join(' '));
G.addWall(0,0,3,1,3,'A',true);G.addWall(5,0,1,3,3,'B',false);G.setW('pillar');G.addWall(10,0,5,1,3,'P',true);
const strikes={30:[1.5,1.5,0.5,1.6],90:[2.2,1.0,0.5,1.6],150:[0.8,2.0,0.5,3.52],200:[5.5,1.5,1.5,1.6],260:[10.5,1.5,0.5,1.6],320:[12.5,1.0,0.5,3.52],380:[13.5,2.0,0.5,3.52]};
const f6=v=>v.toFixed(6);
for(let f=0;f<900;f++){
  if(strikes[f])G.strike(...strikes[f]);
  G.collapse(1/60);G.doWake();G.physics(1/60);
  if(f%15===0){const d=G.debris();let sx=0,sy=0,sz=0,sl=0;for(const q of d){sx+=q.x;sy+=q.y;sz+=q.z;if(q.sl)sl++;}
    let al=[];for(const w of G.all()){if(w.vox){let a=0,b=0;for(let i=0;i<w.vox.alive.length;i++)if(w.vox.alive[i])a++;for(let i=0;i<w.vox.bx.length;i++)b+=w.vox.bx[i]+w.vox.by[i]+w.vox.bz[i];al.push(a+':'+f6(b));}else al.push('i');}
    P('F',f,d.length,sl,f6(sx),f6(sy),f6(sz),al.join(','));}}
fs.writeFileSync(__dirname+'/crumble_js.txt',out.join('\n')+'\n');console.log('js lines',out.length);
