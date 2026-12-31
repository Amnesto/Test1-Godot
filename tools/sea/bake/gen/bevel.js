// 倒角：把兵器、车辆、飞机网格里所有凸出来、凹进去的硬棱切掉一小条，换成法线连续的圆边。钢板有了厚度，棱上能挂住高光，焊缝处像有焊脚
// 只动能两两对上的边；对不上的（悬空的边、几块板搭在一起的）原地不动，所以不会裂缝
const {abs,min,max,hypot,round,sqrt}=Math;
export const BQ={bev:1,seg:2}; // 画质档：bev 要不要倒角，seg 圆件分段的倍数
const SKIP=m=>m===2||m===10||m===20||m===21; // 履带板、黑洞、水洼、玻璃不倒
const DONE=new WeakMap;
export function bevel(g,e0=.013){if(!BQ.bev||!g.i.length||g.i.length>4e5)return g;let r=DONE.get(g);if(!r)DONE.set(g,r=cut(g,e0));return r}
function cut(g,e0){const P=g.p,N=g.n,C=g.c,I=g.i,nv=P.length/3,nt=I.length/3;
 // 同一位置的点归一；同位置里法线也一样的归成一“角”，挪的时候一起挪
 const H=new Map,W=new Int32Array(nv),G=new Int32Array(nv);let nw=0,ng=0;const at=[],gp=[],gn=[],gw=[];
 for(let i=0;i<nv;i++){const k=round(P[i*3]*4000)+','+round(P[i*3+1]*4000)+','+round(P[i*3+2]*4000);let w=H.get(k);if(w===undefined){H.set(k,w=nw++);at.push([])}W[i]=w;const x=N[i*4]/127,y=N[i*4+1]/127,z=N[i*4+2]/127;let q=-1;for(const c of at[w]){const n=gn[c];if(n[0]*x+n[1]*y+n[2]*z>.996){q=c;break}}if(q<0){q=ng++;at[w].push(q);gn.push([x,y,z]);gp.push([P[i*3],P[i*3+1],P[i*3+2]]);gw.push(w)}G[i]=q}
 // 面法线、边
 const F=new Float32Array(nt*3),E=new Map,bad=new Uint8Array(nw);
 for(let t=0;t<nt;t++){const a=I[t*3]*3,b=I[t*3+1]*3,c=I[t*3+2]*3,ux=P[b]-P[a],uy=P[b+1]-P[a+1],uz=P[b+2]-P[a+2],vx=P[c]-P[a],vy=P[c+1]-P[a+1],vz=P[c+2]-P[a+2],x=uy*vz-uz*vy,y=uz*vx-ux*vz,z=ux*vy-uy*vx,l=hypot(x,y,z);if(l<1e-10)continue;F[t*3]=x/l;F[t*3+1]=y/l;F[t*3+2]=z/l;
  for(let e=0;e<3;e++){const i=I[t*3+e],j=I[t*3+(e+1)%3],p=W[i],q=W[j];if(p===q)continue;const k=p<q?p*nw+q:q*nw+p,o=E.get(k),m={t,i,j,h:l/hypot(P[j*3]-P[i*3],P[j*3+1]-P[i*3+1],P[j*3+2]-P[i*3+2])};if(o)o.push(m);else E.set(k,[m])}}
 // 哪些边要倒。每个角记下自己的约束：往里挪的方向和多少
 const K=Array.from({length:ng},()=>[]),L=[];
 for(const o of E.values()){const A=o[0],B=o[1];if(o.length!==2){for(const m of o)bad[W[m.i]]=bad[W[m.j]]=1;continue}
  const a0=G[A.i],a1=G[A.j],b0=G[B.j],b1=G[B.i];if(W[A.i]!==W[B.j]){bad[W[A.i]]=bad[W[A.j]]=1;continue}/* 两边绕向打架 */
  if(a0===b0&&a1===b1)continue;/* 光滑的内边 */
  const f=A.t*3,h=B.t*3,d=F[f]*F[h]+F[f+1]*F[h+1]+F[f+2]*F[h+2],ma=round(C[A.i*4+3]),mb=round(C[B.i*4+3]);
  if(a0===b0||a1===b1||d>.93||d<-.985||SKIP(ma)||SKIP(mb)){bad[W[A.i]]=bad[W[A.j]]=1;continue}
  const e=min(e0,.24*min(A.h,B.h));if(e<.0006){bad[W[A.i]]=bad[W[A.j]]=1;continue}
  for(const[m,u,v]of[[A,a0,a1],[B,b1,b0]]){const p=m.i*3,q=m.j*3,l=hypot(P[q]-P[p],P[q+1]-P[p+1],P[q+2]-P[p+2]),dx=(P[q]-P[p])/l,dy=(P[q+1]-P[p+1])/l,dz=(P[q+2]-P[p+2])/l,t=m.t*3,x=F[t+1]*dz-F[t+2]*dy,y=F[t+2]*dx-F[t]*dz,z=F[t]*dy-F[t+1]*dx;K[u].push([x,y,z,e]);K[v].push([x,y,z,e])}L.push([A,B,a0,a1,b0,b1])}
 if(!L.length)return g;
 // 解出每个角挪到哪
 const X=new Float32Array(ng*3),S=new Float32Array(ng).fill(1);
 for(let c=0;c<ng;c++){if(bad[gw[c]]||!K[c].length)continue;const q=[];for(const k of K[c]){const s=q.find(o=>o[0]*k[0]+o[1]*k[1]+o[2]*k[2]>.985);if(s)s[3]=min(s[3],k[3]);else q.push(k.slice())}if(q.length>2)continue;let x;if(q.length===1)x=q[0].slice(0,3).map(v=>v*q[0][3]);else{const[a,b]=q,cc=a[0]*b[0]+a[1]*b[1]+a[2]*b[2],D=1-cc*cc;if(D<.03||cc<-.93)continue;const al=(a[3]-cc*b[3])/D,be=(b[3]-cc*a[3])/D;x=[0,1,2].map(i=>a[i]*al+b[i]*be);const l=hypot(...x),m=2.4*max(a[3],b[3]);if(l>m)x=x.map(v=>v*m/l)}X[c*3]=x[0];X[c*3+1]=x[1];X[c*3+2]=x[2]}
 // 翻了面的缩回去
 for(let it=0;it<6;it++){let n=0;for(let t=0;t<nt;t++){if(!F[t*3]&&!F[t*3+1]&&!F[t*3+2])continue;const v=[0,1,2].map(e=>{const c=G[I[t*3+e]],s=S[c];return[gp[c][0]+X[c*3]*s,gp[c][1]+X[c*3+1]*s,gp[c][2]+X[c*3+2]*s]}),ux=v[1][0]-v[0][0],uy=v[1][1]-v[0][1],uz=v[1][2]-v[0][2],vx=v[2][0]-v[0][0],vy=v[2][1]-v[0][1],vz=v[2][2]-v[0][2],x=uy*vz-uz*vy,y=uz*vx-ux*vz,z=ux*vy-uy*vx,l=hypot(x,y,z)||1e-12;if((x*F[t*3]+y*F[t*3+1]+z*F[t*3+2])/l<.8){n++;for(let e=0;e<3;e++)S[G[I[t*3+e]]]*=it>3?0:.45}}if(!n)break}
 // 出网格：原来的点挪位，棱上补一条，角上补一片
 const Q=[],J=[],p2=new Float32Array(P);for(let i=0;i<nv;i++){const c=G[i],s=S[c];p2[i*3]+=X[c*3]*s;p2[i*3+1]+=X[c*3+1]*s;p2[i*3+2]+=X[c*3+2]*s}
 const D=g.d,U=g.u,add=(i,col)=>{Q.push(i,col);return nv+Q.length/2-1},nx=new Map,rep=new Map;
 for(const[A,B,a0,a1,b0,b1]of L){const zs=(a,b)=>{const i=a*3,j=b*3;return abs(p2[i]-p2[j])+abs(p2[i+1]-p2[j+1])+abs(p2[i+2]-p2[j+2])<1e-6},ma=round(C[A.i*4+3]),mb=round(C[B.i*4+3]),za=zs(A.i,B.j),zb=zs(A.j,B.i);for(const[u,v]of[[a0,A.i],[a1,A.j],[b0,B.j],[b1,B.i]])if(!rep.has(u))rep.set(u,v);if(za&&zb)continue;const cb=ma===mb?null:A.i,q0=add(A.j,null),q1=add(A.i,null),q2=add(B.j,cb),q3=add(B.i,cb);if(!za)J.push(q0,q1,q2);if(!zb)J.push(q0,q2,q3);nx.set(b0,a0);nx.set(a1,b1)}
 for(let w=0;w<nw;w++){if(bad[w]||at[w].length<3)continue;let s=-1;for(const c of at[w])if(nx.has(c)){s=c;break}if(s<0)continue;const R=[s];let c=nx.get(s);while(c!==undefined&&c!==s&&R.length<12&&gw[c]===w){R.push(c);c=nx.get(c)}if(c!==s||R.length<3)continue;const v=R.map(q=>add(rep.get(q),R[0]===q?null:rep.get(R[0])));for(let i=2;i<v.length;i++)J.push(v[0],v[i-1],v[i])}
 const n2=nv+Q.length/2,o={p:new Float32Array(n2*3),n:new Int8Array(n2*4),c:new Float32Array(n2*4),u:new Float32Array(n2*4),d:new Float32Array(n2*4),nv:n2};o.p.set(p2);o.n.set(N);o.c.set(C);o.u.set(U);o.d.set(D);
 for(let k=0;k<Q.length/2;k++){const i=Q[k*2],m=Q[k*2+1]??i,v=nv+k;for(let e=0;e<3;e++)o.p[v*3+e]=p2[i*3+e];for(let e=0;e<4;e++){o.n[v*4+e]=N[i*4+e];o.c[v*4+e]=C[m*4+e]}const mt=round(C[m*4+3]);if(mt===4||mt===3||mt===12){for(let e=0;e<4;e++)o.u[v*4+e]=U[i*4+e]}else{o.u[v*4+2]=-1;o.u[v*4+3]=-7/* 记号：这是倒角，漆容易磕掉 */}}
 const ix=new(n2>65535?Uint32Array:Uint16Array)(I.length+J.length);ix.set(I);ix.set(J,I.length);o.i=ix;return o}