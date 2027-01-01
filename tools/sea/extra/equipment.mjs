// 按本项目同类装备给出游戏估值。弹道、传感器探测、可靠性和电子战参数并非实测。
export function equipment(put) {
  const add=(type,key,base,name,patch)=>put(type,key,base,{
    name,...patch,src:'估，基于 '+base+' 的游戏参数，见 docs/handoff/naval-extra.md',
  });
  const gun=(...a)=>add('gun',...a), air=(...a)=>add('air',...a);
  const missile=(k,b,name,patch)=>add('missile',k,b,name,{look:b,...patch});
  gun('Xf10','Xr10','法国 100 毫米 55 倍径自动炮',{len:5.5,re:1.2,rounds:300});
  gun('Xf127','Xu54','法国 1948 型 127 毫米炮',{re:4,rounds:180,el:[-10,80],crew:5});
  gun('Xf57','Xr57','法国 1951 型 57 毫米炮',{len:3.42,re:.5,crew:3,rounds:700});
  gun('Xi20','aa_oer','20 毫米机关炮',{kind:'cw',crew:1,rounds:600});
  gun('air_mk12','aa_oer','20 毫米 Mk 12 航炮',{kind:'cw',crew:0,rpm:950,rounds:500});
  gun('air_defa','aa_30ad','30 毫米德法航炮',{rounds:250});
  gun('air_30m','aa_30ad','30 毫米 30 M 791 航炮',{rounds:125});
  add('torp','fr_l3','f55_23','L3 型 550 毫米鱼雷',{run:5000,kn:40,kn2:0,run2:0,w:[300,'tnt']});
  add('torp','fr_l5','u_mk46','L5 型 550 毫米反潜鱼雷',{dia:550,run:7000,kn:35,w:[150,'hbx']});
  missile('am39','exo','AM39「飞鱼」空舰导弹',{m:670,r:50,min:4,gap:2});
  missile('mm40','exo','MM40「飞鱼」舰舰导弹',{m:870,r:70,min:4,cruise:9});
  missile('crot','ssp','「海响尾蛇」舰空导弹',{v:740,r:12,min:.8,m:85,wh:[14,6,'hbx'],floor:5,ceil:6000,guide:2,pk:.51,pkl:.46});
  missile('ast15','ast30','「紫菀」15 舰空导弹',{look:'sm2',r:30,min:1.7,m:310,ceil:13000,v:1000});
  missile('mag2','aim9l','R550「魔术」II 空空导弹',{r:13,m:89});
  missile('mica','aim120','「米卡」电磁型空空导弹',{look:'aim7f',r:60,m:112});
  const fn={look:'f8fn',kt:470,mx:1000,st:131,cl:100,ce:17500,m:13.5,rcs:7,radar:38,hp:1.3,span:10.87,len:16.61,fold:6.82,gun:'air_mk12',crew:1};
  air('f8fn','f4n','F-8E（FN）「十字军」战斗机',{...fn,aam:['aim9b',2]});
  air('f8fn2','f4n','F-8E（FN）「十字军」战斗机（魔术 II）',{...fn,aam:['mag2',2]});
  const e={look:'etd4',span:9.6,len:14.35,fold:7.68,crew:1,kt:445,mx:585,gun:'air_defa',bomb:['bm_mk83',2]};
  air('etd4','a4e','「军旗」IV M 攻击机',e);
  for(const [look,radar,label] of [['sue',50,'超级军旗'],['sem',80,'超级军旗改']]){
    const jet={...e,look,radar,len:14.31,kt:450,mx:625,m:10.2};
    air(look,'a4e','「'+label+'」攻击机',jet);
    air(look+'a','a4e','「'+label+'」反舰型',{...jet,roles:[4],asm:['am39',1],bomb:undefined});
  }
  air('rafm','f4n','「阵风」M F1 战斗机',{look:'rafm',crew:1,span:10.9,len:15.27,m:16.4,kt:500,mx:1030,st:120,cl:210,ce:15200,radar:110,rcs:4,aam:['mica',2,'mag2',2],gun:'air_30m'});
  air('lynxf','lnx','「山猫」Mk 4 反潜直升机',{look:'lynxf',crew:3,asm:undefined,torp:'u_mk46'});
  for(const [key,base,name] of [
    ['fr23','t965','DRBV-23B 对空雷达'],['fr15','t992','DRBV-15 对海搜索雷达'],
    ['fr26','sps48a','DRBV-26 远程搜索雷达'],['fr20','sps6','DRBV-20 对空雷达'],
    ['fr31','spg53','DRBC-31 炮瞄雷达'],['fr03','t2016','DUBV-23 舰壳声呐'],
    ['fr10','t177','DUBV-1 声呐'],['fr90','t912','火控雷达'],['frar','t996','阿拉贝尔多功能雷达'],
  ]) add('sensor',key,base,name,{});
}
