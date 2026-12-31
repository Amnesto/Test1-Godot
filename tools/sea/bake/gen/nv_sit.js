// 船上的零件要有地方站：往脚下找最近的一层甲板或房顶，够不着就垫高、挪位置或放下去
const {min,max,abs}=Math;
// 从 (x,z) 往下，不高于 y0 的最高一个面；没有就是 null
export const foot=(m,x,z,y0)=>{const P=m.P,I=m.I;let b=-1e9;for(let t=0;t<I.length;t+=3){const a=I[t]*3,c=I[t+1]*3,d=I[t+2]*3,ax=P[a]-x,cx=P[c]-x,dx=P[d]-x;if(ax>0&&cx>0&&dx>0||ax<0&&cx<0&&dx<0)continue;const az=P[a+2]-z,cz=P[c+2]-z,dz=P[d+2]-z;if(az>0&&cz>0&&dz>0||az<0&&cz<0&&dz<0)continue;const D=(cx-ax)*(dz-az)-(dx-ax)*(cz-az);if(abs(D)<1e-6)continue;const u=(cx*dz-dx*cz)/D,v=(dx*az-ax*dz)/D,w=1-u-v;if(u<-1e-4||v<-1e-4||w<-1e-4)continue;const y=u*P[a+1]+v*P[c+1]+w*P[d+1];if(y<=y0+.3&&y>b)b=y}return b>-1?b:null};
// 给一个零件找位置。mx 悬空超过这么多就放下去（离脚下 k）；mv 前后几米内有同样高的地方就挪过去。返回 [y, z, 脚下多高]
export const sit=(Y,x,z,y,{mx=2.2,k=.8,mv=0}={})=>{const m=Y.m,b=foot(m,x,z,y);if(b!=null&&y-b<=mx)return[y,z,b];if(mv)for(const d of[1.5,-1.5,3,-3,4.5,-4.5,6,-6]){const q=foot(m,x,z+d,y+1.4);if(q!=null&&y-q<1.6)return[max(y,q),z+d,q]}return b==null?[y,z,y]:[b+k,z,b]};
