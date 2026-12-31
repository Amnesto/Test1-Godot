// 3×4 矩阵的小工具（按行存 12 个数）
export const M4={id:()=>[1,0,0,0,0,1,0,0,0,0,1,0],
 // 位置 + 航向、俯仰（抬头为正）、侧倾（向右压为正）
 pose(x,y,z,h,p=0,r=0){const cy=Math.cos(h),sy=Math.sin(h),cx=Math.cos(-p),sx=Math.sin(-p),cz=Math.cos(r),sz=Math.sin(r);return[cy*cz+sy*sx*sz,-cy*sz+sy*sx*cz,sy*cx,x,cx*sz,cx*cz,-sx,y,-sy*cz+cy*sx*sz,sy*sz+cy*sx*cz,cy*cx,z]},
 // 按地面坡度贴着放：up 是法线
 lay(x,y,z,h,u){const f=[Math.sin(h),0,Math.cos(h)],d=f[0]*u[0]+f[2]*u[2];let a=[f[0]-u[0]*d,-u[1]*d,f[2]-u[2]*d];const l=Math.hypot(...a)||1;a=a.map(v=>v/l);const s=[u[1]*a[2]-u[2]*a[1],u[2]*a[0]-u[0]*a[2],u[0]*a[1]-u[1]*a[0]];return[s[0],u[0],a[0],x,s[1],u[1],a[1],y,s[2],u[2],a[2],z]},
 mul(a,b){const o=new Array(12);for(let i=0;i<3;i++)for(let j=0;j<4;j++)o[i*4+j]=a[i*4]*b[j]+a[i*4+1]*b[4+j]+a[i*4+2]*b[8+j]+(j===3?a[i*4+3]:0);return o},
 pt(a,p){return[a[0]*p[0]+a[1]*p[1]+a[2]*p[2]+a[3],a[4]*p[0]+a[5]*p[1]+a[6]*p[2]+a[7],a[8]*p[0]+a[9]*p[1]+a[10]*p[2]+a[11]]},
 // 坐在机器里的人：机身位姿 m、座位 (x,y,z)、朝向 h。返回 [X,Y,Z,航向,打包好的俯仰侧倾]；c 1 腰以下不画 2 站着的，腰以下不画
 seat(m,x,y,z,h=0,c=0){const q=h?M4.mul(m,M4.pose(0,0,0,h)):m,p=M4.pt(m,[x,y,z]),e=Math.asin(Math.max(-1,Math.min(1,q[6]))),r=Math.atan2(q[4],q[5]),E=Math.max(0,Math.min(1023,Math.round((e/Math.PI+.5)*1024))),R=((Math.round((r/6.2831853+.5)*2048)%2048)+2048)%2048;return[p[0],p[1],p[2],Math.atan2(q[2],q[10]),16+(E*2048+R)*4+c]},
 inv(m){const[a,b,c,x,d,e,f,y,g,h,i,z]=m;return[a,d,g,-(a*x+d*y+g*z),b,e,h,-(b*x+e*y+h*z),c,f,i,-(c*x+f*y+i*z)]},
 rows:a=>[[a[0],a[1],a[2],a[3]],[a[4],a[5],a[6],a[7]],[a[8],a[9],a[10],a[11]]]};
