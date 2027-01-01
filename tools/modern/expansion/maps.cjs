'use strict';
// 原战场的地形、道路、建筑与碰撞数据原样继承。独立索引、土色、农田和地名属于新战场。
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib');
const sites=[
    ['运河西岸',91,'运河横穿平原，南面是道路交会处，北面是临水的村庄。坡度很缓，桥头和树丛是最显眼的掩护。',{fl:.65,fs:.84,gh:.26,so:[.236,.188,.125]},'北岸村庄','南岸路口'],
    ['装甲走廊',92,'两列丘陵夹着一条狭长的通道，河道与道路在低地交错。耕地沿坡展开，山脚村落控制着进出口。',{fl:.68,fs:1.18,gh:.17,so:[.207,.167,.121]},'谷口村庄','南侧小镇'],
    ['沙丘遭遇',19,'公路从两座低丘之间穿过，北侧有一条季节性河流。河边村落和废弃土堡周围是少有的遮蔽物。',{so:[.366,.274,.172],gh:.09},null,null],
    ['北方林道',93,'针叶林和荒地分割了这片平原。交通线穿过林间空地，北端的村落与南侧小镇各有一条路通往林缘。',{fl:.38,fs:1.16,gh:.31,so:[.188,.156,.11]},'林地北村','南侧林场'],
    ['沙漠公路',75,'沙砾平地上只有低矮的山脊与散落的工事。沿公路向前，路肩的浅沟能遮住一部分步兵。',{so:[.472,.346,.221],gh:.035},'北侧山脊','南侧集结地'],
    ['城郊交火',94,'城郊的楼群和围墙分割了射界。横穿街区的空地障碍较少，车辆可在那里调头。',{so:[.238,.19,.132],gh:.025},'北部广场','南部街口']
];
module.exports=function maps(g,root) {
    const dir=path.join(root,'data','land'),get=file=>fs.readFileSync(path.join(dir,file));
    const save=(file,bytes)=>{const f=path.join(dir,file);if(!fs.existsSync(f)||!get(file).equals(Buffer.from(bytes)))fs.writeFileSync(f,bytes);};
    const c=JSON.parse(get('common.json')), rows=JSON.parse(get('maps.json'));
    for(const [i,[name,base,t,visual,north,south]] of sites.entries()){
        const n=153+i,src=rows[base],id=src.id,f='m'+n;
        if((c.ids[n]&&c.ids[n]!==name)||(!c.ids[n]&&c.ids.length!==n))throw Error('地图编号冲突 '+f);
        const battle=Object.values(g.FAME).flat().find(e=>e.n===name);
        if(!battle||battle.mapId!==id)throw Error('地貌不符 '+name);
        battle.mapId=name;
        function details(d){
            Object.assign(d,visual,{t});
            if(north&&d.pn)d.pn[3]=north;
            if(south&&d.ps)d.ps[3]=south;
            return d;
        }
        c.ids[n]=name;
        c.LMAP[name]=details(structuredClone(c.LMAP[id]));
        rows[n]={...src,f,id:name,t};
        for(const ext of ['land','view']){
            const b=get(src.f+'.'+ext),skip=12+b.readUInt32LE(8);
            if(b.toString('ascii',0,4)!=='ERC1')throw Error('地图包格式不符 '+src.f);
            const header=JSON.parse(zlib.brotliDecompressSync(b.subarray(12,skip)));
            header.id=name;
            if(ext==='land'){header.n=n;header.desc.n=name;details(header.desc);}
            const raw=Buffer.from(JSON.stringify(header)),br=zlib.brotliCompressSync(raw,{params:{[zlib.constants.BROTLI_PARAM_QUALITY]:7}});
            const prefix=Buffer.alloc(12);prefix.write('ERC1');prefix.writeUInt32LE(raw.length,4);prefix.writeUInt32LE(br.length,8);
            save(f+'.'+ext,Buffer.concat([prefix,br,b.subarray(skip)]));
        }
    }
    save('common.json',JSON.stringify(c));save('maps.json',JSON.stringify(rows));
};
