// 船艉彩绘和旗：网页版是每条船现画一张带名字的图，这里画成不带名字的底图，名字运行时再写（字模一起打包，读法在 sim/Sea/Hull/SeaTex.cs）。
// 画布要浏览器，用本机的 Edge 无窗口打开一个拼好的网页，画完把图写在网页正文里吐出来。用法：node tex.mjs 临时目录 输出目录(data/sea/tex)
import fs from 'node:fs';import path from 'node:path';import zlib from 'node:zlib';import {spawnSync} from 'node:child_process';import {gen} from './load.mjs';
const [,,tmp,out]=process.argv,here=new URL('./gen/',import.meta.url),{ALL}=await gen('nv_fleet'),{PAINT,TRAF,natOf}=await gen('nv_data'),hist=TRAF.ships();fs.mkdirSync(tmp,{recursive:true});fs.mkdirSync(out,{recursive:true});
const db=JSON.parse(fs.readFileSync(new URL('../../../data/sea/db.json',import.meta.url),'utf8'));
// 同一个国家的船轮着用几种漆：gb 纳尔逊式，fr ep 几种黄条红条……见 nv_scen/PT
const PT={gb:['gb'],fr:['fy','fr2','fy1'],ge:['geo'],fk:['lou'],rs:['rus'],ep:['sy','sr'],ao:['fy'],ru:['rus','fy'],am:['gb']},jobs={},at={},pic=(id,j)=>{jobs[id]??=j;return id};
// 老帆船：图只跟炮甲板层数、漆、哪一国的金色和纹章有关
for(const[k,c]of Object.entries(ALL)){const nats=db.SHIP[k].nats;if(!c.fam){const L={},W=[...nats.flatMap(n=>(c.pt?[c.pt]:PT[n]||['fy']).map(p=>[p,n])),...hist.filter(s=>s.cls===k).map(s=>[s.pt,natOf(s)])];for(const[p,n]of W){const P=PAINT[p],g=n==='fr'?'fr':n==='sp5'?'sp':n==='gb'?'gb':'x',q=[c.d>2?3:c.d>1?2:1,P.base,P.band[0],g].join('|');L[p]??=pic(q,{t:'old',c:{d:c.d},P:{base:P.base,band:P.band},n:n})}at[k]=L}
 else if((c.fam==='wood'||c.fam==='oar'&&c.gs)&&c.pl?.st!=='plain')at[k]={'':pic(k,{t:'wood',s:{en:'',cls:k,nat:nats[0]},c:{fam:c.fam,gs:c.gs,L:c.L,pl:c.pl}})}}
const src=f=>fs.readFileSync(new URL(f,here),'utf8').replace(/^import .*$/gm,'').replace(/\bexport (?=const|function|let)/g,''),chars=[...new Set([...Object.values(db.SHIP).flatMap(s=>s.nm||[]),...hist.map(s=>s.en)].map(s=>(s.split('|').pop()||'').toUpperCase()).filter(s=>/[A-Z]/.test(s)).join('')+"ABCDEFGHIJKLMNOPQRSTUVWXYZÀÂÄÇÈÉÊËÎÏÔÖÙÛÜÑÁÍÓÚÅÆØ0123456789 .,'’-&/()")].sort().join('');
const html=`<!doctype html><meta charset=utf-8><body><script>window.onerror=(m,u,l,c)=>{document.title='坏 '+m+' 第 '+l+' 行 '+c}</script><script>
class CT{constructor(e){this.image=e}dispose(){}}const T={CanvasTexture:CT};
const {lis,crown,eagle,burg,dragon}=(()=>{${src('fx_flag.js')}
return{lis,crown,eagle,burg,dragon}})();
${src('nv_deco.js')}
const O={},url=(e,q)=>e.toDataURL('image/webp',q).split(',')[1];
for(const[k,j]of Object.entries(${JSON.stringify(jobs)})){const t=j.t==='old'?sternOld({en:'',side:0,cls:k},j.c,j.P,j.n):stern(j.s,j.c);O['s:'+k]=[t.image.width,t.image.height,url(t.image,.93)]}
for(const k of [...Object.keys(DRAW),'gbE','gbJ','gbW','gbB','frC','es',...Object.keys(PENC).map(k=>'p:'+k),'pen','penF','penS']){const e=k.startsWith('pen')?flagOld(k):flagT(k).image;O['f:'+k]=[e.width,e.height,url(e,.95)]}
{const E=96,C=${JSON.stringify(chars)},e=document.createElement('canvas'),x=e.getContext('2d',{willReadFrequently:true}),F='700 96px Georgia,"Times New Roman",serif';x.font=F;const H=132,B=100,W=2048,G=[];let X=2,Y=0;for(const c of C){const w=x.measureText(c).width,p=Math.ceil(w)+12;if(X+p>W){X=2;Y+=H}G.push([X+6,Y,+w.toFixed(2)]);X+=p}e.width=W;e.height=Y+H;x.font=F;x.fillStyle='#fff';x.textBaseline='alphabetic';[...C].forEach((c,i)=>x.fillText(c,G[i][0],G[i][1]+B));const d=x.getImageData(0,0,W,Y+H).data,a=new Uint8Array(W*(Y+H));for(let i=0;i<a.length;i++)a[i]=d[i*4+3];let s='';for(let i=0;i<a.length;i+=8192)s+=String.fromCharCode(...a.subarray(i,i+8192));
 const K={};for(const a of C)for(const b of C){const k=x.measureText(a+b).width-x.measureText(a).width-x.measureText(b).width;if(Math.abs(k)>.4)K[a+b]=+k.toFixed(2)}O.letters={em:E,h:H,base:B,w:W,rows:Y+H,mid:x.measureText('H').actualBoundingBoxAscent/2,chars:C,at:G,kern:K,a:btoa(s)}}
O.zi=ZI;O.font=[document.fonts.check('20px KaiTi','楷'),document.fonts.check('20px STKaiti','楷'),document.fonts.check('20px Georgia','G')];document.body.innerHTML='<pr'+'e>'+JSON.stringify(O)+'</pre>';document.title='done';
</script>`;
const page=path.join(tmp,'tex.html');fs.writeFileSync(page,html);const exe=['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe','C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(f=>fs.existsSync(f));
const r=spawnSync(exe,['--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check','--disable-extensions','--disable-background-networking','--disable-sync','--disable-component-update','--force-color-profile=srgb','--user-data-dir='+path.join(tmp,'edge'),'--virtual-time-budget=60000','--dump-dom','file:///'+page.replace(/\\/g,'/')],{maxBuffer:1<<29,timeout:100000}),dom=r.stdout?.toString('utf8')??'',m=dom.match(/<pre>([\s\S]*?)<\/pre>/);if(!m){console.log('没画出来',r.status,r.error?.message,dom.match(/<title>.*?<\/title>/)?.[0],r.stderr?.toString().slice(0,900));process.exit(1)}
const O=JSON.parse(m[1].replace(/&lt;/g,'<').replace(/&gt;/g,'>').replace(/&amp;/g,'&')),b64=s=>Buffer.from(s,'base64');
// 数据包的写法和 sim/Io/Pak.cs 一样
function pak(file,json,segs){const br=b=>zlib.brotliCompressSync(b,{params:{[zlib.constants.BROTLI_PARAM_QUALITY]:11,[zlib.constants.BROTLI_PARAM_LGWIN]:24}}),i32=(...a)=>{const b=Buffer.alloc(a.length*4);a.forEach((v,i)=>b.writeInt32LE(v,i*4));return b},j=Buffer.from(JSON.stringify(json)),jz=br(j),L=segs.map(([n,d,f=0,s=1])=>{const z=Buffer.from(d);if(f===1)for(let i=d.length-1;i>=0;i--)z[i]=d[i]-(i%s===0?i>=s?d[i-s]:0:d[i-1]);return{n:Buffer.from(n),raw:d.length,z:br(z),f,s}});
 fs.writeFileSync(file,Buffer.concat([Buffer.from('ERC1'),i32(j.length,jz.length),jz,i32(L.length),...L.map(e=>Buffer.concat([Buffer.from([e.n.length]),e.n,i32(e.raw,e.z.length),Buffer.from([e.f]),i32(e.s)])),...L.map(e=>e.z)]));return fs.statSync(file).size}
// 名字牌：[左, 上, 宽, 高, 字中线 x, 字中线 y, 最大字高, 最宽, 最小字高]，按图的宽高算；g 金色
const pics={},S=[],F=[],flags={};for(const[k,v]of Object.entries(O)){if(k.startsWith('s:')){const id=k.slice(2),j=jobs[id],old=j.t==='old',W=old?768:512;S.push([id,b64(v[2])]);pics[id]={w:v[0],h:v[1],name:old?[.36,.915,46/512,.72*.86,1/512]:[.36,.93,38/512,.72*.88,10/512],g:old?j.n==='fr'?'#c9a24a':j.n==='sp5'?'#caa03e':'#cdaa5c':j.c.pl.tr&&j.c.pl.tr!=='#1b1a1a'?j.c.pl.tr:'#c9a24a'}}else if(k.startsWith('f:')){F.push([k.slice(2),b64(v[2])]);flags[k.slice(2)]=[v[0],v[1],+(O.zi[k.slice(2)]??0)]}}
const Lt=O.letters,a=b64(Lt.a);delete Lt.a;console.log('字体（楷体、华文楷体、Georgia）',O.font.join(' '),'字模',Lt.chars.length,'个',Lt.w+'×'+Lt.rows,'字距',Object.keys(Lt.kern).length);
console.log('船艉图',S.length,'张，',Object.keys(at).length,'种船',pak(path.join(out,'stern.prc'),{v:1,ship:at,pic:pics,letters:Lt},[...S,['letters',a,1,Lt.w]]),'字节；旗',F.length,'面',pak(path.join(out,'flags.prc'),{v:1,flag:flags,ens:db.ENS},F),'字节');
if(process.env.PNG){for(const[n,d]of[...S,...F])fs.writeFileSync(path.join(tmp,n.replace(/[|:#]/g,'_')+'.webp'),d)}
