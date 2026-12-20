// Runs the REAL JS from WebPreview source (Assets/WebSource/index_game_logic.html.txt) for dig/walls/movement and dumps a trace.
const fs=require('fs');const L=fs.readFileSync(__dirname+'/../../Assets/WebSource/index_game_logic.html.txt','utf8').split('\n');
const sl=(a,b)=>L.slice(a-1,b).join('\n');
const find=(re,from=0)=>{for(let i=from;i<L.length;i++)if(re.test(L[i]))return i+1;throw new Error('not found '+re);};
const l201=sl(201,201).replace(/sel=null,/,'').replace(/let orient='front',nwCol='#c99b5e';/,'');
const eBuild=find(/^  buildList\(\);\}/,842);
const src=[l201,sl(156,192),sl(825,eBuild),sl(999,1006),sl(1015,1020),sl(1027,1028)].join('\n');
const dStart=find(/^  if\(COVER\)return;/,960),dEnd=find(/^  else if\(btn===2\)/,dStart);
const dig=sl(dStart,dEnd).replace(/\}\s*$/,"");
const code=`
const document={getElementById(){return {}}};let wake=()=>{},syncFloor=()=>{},buildList=()=>{},sel=null,orient='front',nwCol='#c99b5e',wType='standard';
const pl={x:0.5,z:0.5};const keys={};
${src}
const inv={};LAYER.concat(ORE.slice(1)).forEach(n=>inv[n]=0);
function mine(btn,c){ if(!c||!inMap(c.x,c.z))return; ${dig} }
return {depths,inv,pl,keys,walls:()=>walls,setCover,regenerate,addWall,buildRoom,mine,move,canStand,oreAt,demoDepth,genDepths};`;
const G=new Function(code)();
const out=[];const P=(...a)=>out.push(a.join(' '));
// 1) depth + ore grid
let h=0;for(let x=-320;x<320;x+=7)for(let z=-320;z<320;z+=5){P('D',x,z,G.demoDepth(x,z),G.oreAt(x,z,1),G.oreAt(x,z,2),G.oreAt(x,z,3));}
// 2) scripted scenario: cover off, dig a spot repeatedly, fill, rooms, walk into walls
G.setCover(false);
let cnt=0;for(let x=-320;x<320&&cnt<8;x++)for(let z=-320;z<320&&cnt<8;z++){if(G.depths[(x+320)+(z+320)*640]>0){cnt++;}}
G.pl.x=-10.3;G.pl.z=3.4;
const cells=[[-9,3],[-8,4],[-11,2],[-12,5],[-7,3],[-9,6],[-10,3],[-10,4]];
for(let r=0;r<5;r++)for(const [x,z] of cells){G.mine(0,{x,z});P('M0',x,z,G.depths[(x+320)+(z+320)*640],JSON.stringify(G.inv));}
for(const [x,z] of cells){G.mine(2,{x,z});P('M2',x,z,G.depths[(x+320)+(z+320)*640],JSON.stringify(G.inv));}
G.setCover(true);G.setCover(false);P('cover',G.depths.reduce((a,b)=>a+b,0));
for(const k of ['full','frontRow','frontBack','openFront','single']){G.buildRoom(k,3,3,1);}
P('walls',G.walls().length,G.walls().map(w=>[w.x,w.z,w.w,w.d,w.ax?1:0].join(',')).slice(0,40).join('|'));
G.pl.x=0.5;G.pl.z=0.5;
const dirs=[[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,0,1],[1,0,1,0],[0,1,0,1]];
for(let i=0;i<600;i++){const d=dirs[(i/50|0)%dirs.length];G.keys.KeyD=!!d[0];G.keys.KeyA=!!d[1];G.keys.KeyW=!!d[2];G.keys.KeyS=!!d[3];G.move(1/60);if(i%20==0)P('P',G.pl.x.toFixed(6),G.pl.z.toFixed(6));}
fs.writeFileSync(__dirname+'/gameplay_js.txt',out.join('\n')+'\n');console.log('js lines',out.length);
