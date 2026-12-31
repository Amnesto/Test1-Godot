// 飞行甲板的尺寸：照网页版 nv_deck.js 的 deckOf 和 nv_deck2.js 的 plan 算，只留摆东西用得着的数。x 左舷为正。
// 出来的 edge 是 [z, 左边宽, 右边宽]；ob 挡路的 [x0,x1,z0,z1]；lf 升降机 [x,z,半宽,半长,是不是挂在舷外]；ct 弹射器 [x0,z0,x1,z1]；vs 直升机和垂直起降的停机点 [x,z]
const {min,max,abs,atan2,hypot}=Math,mix=(a,b,t)=>a+(b-a)*t;
export function deckOf(c){const q=(c.lay||[]).find(l=>l[0]==='fd');if(!q&&!c.cv)return null;const o=q?q[1]:{h:8,z0:-c.L*.46,z1:c.L*.46,w:13},y=c.fb+o.h,ob=[];
 for(const l of c.lay||[])if(l[0]==='blk'&&abs(l[4]?.x||0)>8){let h=l[2];for(const[w,bk,f,d]of l[3]){h+=d;if(h>o.h+.6)ob.push([l[4].x-w,l[4].x+w,l[1]-bk,l[1]+f])}}
 if(o.P){const P=o.P,z0=P[0][0],z1=P.at(-1)[0],L=z1-z0,ed=(z,j)=>{if(z<=P[0][0])return P[0][j];for(let i=1;i<P.length;i++)if(z<=P[i][0])return mix(P[i-1][j],P[i][j],(z-P[i-1][0])/((P[i][0]-P[i-1][0])||1));return P.at(-1)[j]};
  for(const b of o.ob||[])ob.push(b);const lf=(o.lf||[]).map(([z,hl,w,x=0])=>[x,z,w,hl,abs(x)+w>ed(z,x<0?1:2)+1?1:0]),A=o.an,D={y,z0,z1,edge:P.map(p=>[p[0],p[2],p[1]]),ob,lf,ct:(o.ct||[]).map(([a,b,p,r])=>[b,a,r,p]),vs:(o.vs||[]).map(([z,x])=>[x,z]),ski:o.sk?1:0,down:5.8,hg:o.hg||null};
  if(A){const k=A.td??.27,aa=atan2(A.x1-A.x0,A.z1-A.z0),td=mix(A.z0,A.z1,k);D.td=[mix(A.x0,A.x1,k),td];D.dir=aa;D.stop=min(92,(A.z1-td)*.72);D.strip=[A.x0,A.z0,A.x1,A.z1,A.w]}else{D.td=[0,z0+L*.4];D.dir=0;D.stop=40}
  D.bar=min(z0+L*.62,D.td[1]+D.stop+12);D.front=max(D.bar,z0+L*.7);return D}
 const w=typeof o.w==='number'?[[o.z0,o.w*.86],[o.z0+7,o.w],[o.z1-16,o.w],[o.z1,o.w*(o.nose??.62)]]:o.w,L=o.z1-o.z0;
 for(const g of c.mg||[])if(g.y!=null&&g.y>y-.6)for(const[z,x]of g.ps||[])if(abs(x)>6){const r=(g.r||1.7)+.4;ob.push([x-r,x+r,z-r,z+r])}
 return{y,z0:o.z0,z1:o.z1,edge:w.map(p=>[p[0],p[1],p[1]]),ob,lf:(o.lf||[]).filter(l=>abs(l[3]||0)<8).map(([z,hl,hw,x=0])=>[x,z,hw,hl,0]),ct:[],vs:[],ski:0,down:5.8,hg:o.hg||null,td:[0,o.z0+max(14,L*.09)],dir:0,stop:min(34,L*.21),bar:o.z0+L*.43,front:o.z0+L*.55}}
// 后甲板的直升机平台
export const heloOf=c=>(c.lay||[]).filter(l=>l[0]==='hd').map(([,z0,z1,w,b=0,o])=>({z0,z1,w,b,x:o?.x||0}));
