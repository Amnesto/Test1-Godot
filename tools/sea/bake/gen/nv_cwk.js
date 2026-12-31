// 冷战船型表共用的写法：船形、涂装、炮位、桅杆、潜艇。给 nv_cls7.js（六十年代）和 nv_cls8.js（八十年代）用
export const M=(t,g,n,p,d,a,o={})=>({t,g,n,p:typeof p[0]==='number'?[p]:p,d,a,...o});
// 封闭炮塔：gm 中线上（z 正朝前、负朝后），gs 两舷各一座；st 炮塔样子（见 nv_iron10.js 的 GM）b 座圈离脚下多高，y 离水面多高
export const gm=(g,n,z,st,o={})=>M('gm',g,n,[z,0],o.d??(z>0?0:180),o.a||145,{st,b:o.b??.35,...o});
export const gs=(g,n,z,x,st,o={})=>M('gm',g,n,(Array.isArray(z)?z:[z]).map(q=>[q,x]),90,80,{st,b:.3,rs:o.rs??0,...o});
// 老式炮塔（二战留下来的）
export const tc=(g,n,z,b=1.2,o={})=>M('tur',g,n,[z,0],z>0?0:180,o.a||142,{b,...o});
export const S=(o,hu)=>({fam:'iron',prop:'steam',bat:[],d:0,h:o.fb*.5,dh:2,H:30,cr:[6,0],idk:1,hp:Math.round(o.L*o.B*(o.hk||1)),nm3:[0,1,2].filter(i=>!(o.ms||[]).some(m=>m.i===i)),...o,hu});
// 船形：dd 五六十年代的驱逐舰（飞剪艏、方艉）；ms 七八十年代的（艏更尖、艉更宽、外飘大）；bb 战列舰巡洋舰；cv 航空母舰；mb 滑行快艇；lb 普通小艇、猎潜艇；sb 柴电潜艇
export const dd=(fb,o={})=>({b0:.06,b1:.30,n0:1.45,n1:1.9,m0:1,m1:.82,a0:.18,tr0:.04,tr1:.62,k0:1.5,k1:2.3,mS:.7,tum:0,shA:.1,shF:1.1,stem:[[-2.5,-1.2],[0,0],[fb,3.2]],strn:[[-2.5,-1.6],[0,0],[fb,.9]],...o});
export const ms=(fb,o={})=>dd(fb,{b0:.02,b1:.32,n1:2.0,m1:.80,a0:.16,tr1:.78,shF:1.2,fl:.06,stem:[[-2.5,-1.4],[0,0],[fb,4.6]],strn:[[-2.5,-1.6],[0,0],[fb,.8]],...o});
export const bb=(fb,o={})=>({b0:.10,b1:.30,n0:1.55,n1:2.0,m0:.98,m1:.80,a0:.24,tr0:.02,tr1:.22,k0:1.6,k1:2.3,mS:.64,tum:.01,shA:.2,shF:1.7,stem:[[-3.6,-2.0],[0,0],[fb,4.6]],strn:[[-3.6,-3.4],[0,0],[fb,1.4]],...o});
export const cv=(fb,o={})=>({b0:.10,b1:.42,n0:1.6,n1:2.2,m0:.96,m1:.72,a0:.22,tr0:.04,tr1:.52,k0:1.6,k1:2.4,mS:.7,tum:0,shA:0,shF:.3,stem:[[-4,-2.2],[0,0],[fb,5.2]],strn:[[-4,-4],[0,0],[fb,1.0]],...o});
export const mb=(fb,o={})=>({b0:0,b1:.26,n0:1.5,n1:1.9,m0:1,m1:.85,a0:.7,tr0:.6,tr1:.90,k0:1.5,k1:2.2,mS:.7,tum:0,shA:.0,shF:.55,stem:[[-1,-.8],[0,0],[fb,1.3]],strn:[[-1,-.4],[0,0],[fb,.2]],...o});
export const lb=(fb,o={})=>dd(fb,{b0:.0,b1:.28,a0:.35,tr0:.25,tr1:.78,shF:.75,stem:[[-1.5,-.9],[0,0],[fb,1.6]],strn:[[-1.5,-.7],[0,0],[fb,.4]],...o});
export const sb=fb=>({b0:.10,b1:.22,n0:1.6,n1:1.8,m0:.9,m1:.7,a0:.10,tr0:0,tr1:.02,k0:1.5,k1:1.7,mS:.8,tum:.24,shA:0,shF:.55,stem:[[-2,-.6],[0,0],[fb,1.4]],strn:[[-2,-2.2],[0,0],[fb,.6]]});
// 桅：po 落在甲板上的，up 从 y0 高处起；y0 是离水面的高
export const po=(i,z,H,o={})=>({i,z,H,lo:1,r:H*.006+.06,ns:2,rt:0,sh:.75,...o}),up=(i,z,H,y0,o={})=>po(i,z,H,{y0,dk0:y0,ns:0,r:.16,...o});
// 涂装。hu 船体 sup 上层 dk 甲板 bt 水线带 bl 水下
export const pal=(hu,sup,o={})=>({bl:'#6a2a22',bt:'#1b1d1f',hu,up2:hu,sup,tr:sup,gt:sup,fun:sup,dk:'#4c5254',mast:sup,top:sup,boat:'#848b8c',bc:sup,...o});
// 美国：雾灰一色、深灰甲板。英国：浅灰，1982 年以后换成深一档的灰、绿甲板。苏联：蓝灰、红褐色甲板。中国：浅灰、甲板深灰里带红。越南：深灰绿
export const US=pal('#7f8a8f','#858f93',{ts:'u2',dk:'#454b4e',bl:'#7a2f26',lc:'#8a9396'}),GB=pal('#8b979c','#929da1',{ts:'g2',dk:'#4f5c54',bl:'#6e2c26'}),GB8=pal('#6c787e','#727d83',{ts:'g2',dk:'#46534c',bl:'#6e2c26'}),RU=pal('#75828a','#7d8a91',{ts:'r2',dk:'#6b3e33',bl:'#6f2d27',bt:'#c9ccc6'}),RU6=pal('#6d7a81','#78858b',{ts:'r2',dk:'#64463c',bl:'#6f2d27'}),CN=pal('#929da1','#98a2a5',{ts:'jp',dk:'#5f4a42',bl:'#6f2d27'}),VN=pal('#626e69','#6a7671',{ts:'jp',dk:'#4d4f49',bl:'#5e2b26'});
// 潜艇：hull 水线以上，lo 水线以下
export const spal=(P,hu,lo,o={})=>({...P,hu,up2:hu,sup:hu,tr:hu,gt:hu,mast:'#565d60',dk:o.dk||'#1f2325',bt:lo,bl:lo,...o});
// 核潜艇：给长、宽、吃水和回转体参数，露出水面的高自己算。nk 见 nv_yard.js 的 loft 和 nv_keel.js 的 nkeel
export const N=(o,nk)=>{const rv=nk.rv||o.B/2,fb=Math.max(.6,2*rv-o.dr);return{fam:'iron',prop:'steam',bat:[],d:0,h:.6,dh:2,H:10,cr:[2,0],idk:1,rl:0,ms:[],nm3:[0,1,2],sf:2,sub:1,nuc:1,mt:[],hp:Math.round(o.L*o.B*(o.hk||1.1)),tum:0,...o,fb,nk:{b0:.62,n0:2.3,a0:.30,k:1.75,...nk,rv},hu:{shA:0,shF:0,stem:[[-20,0],[20,0]],strn:[[-20,0],[20,0]],tr1:0}}};
