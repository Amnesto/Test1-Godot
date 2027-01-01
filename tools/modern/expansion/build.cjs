'use strict';
// 在仓库根目录运行 node tools/modern/expansion/build.cjs。可提供完整数据副本所在根目录做隔离重建。
const fs=require('node:fs'),path=require('node:path');
const root=process.argv[2]||'.';
const read=f=>fs.readFileSync(path.join(root,f),'utf8');
function write(f,s){
    if(read(f)!==s)fs.writeFileSync(path.join(root,f),s);
}
const game='data/db/game.json',proc='data/proc/arm.json';
const g=JSON.parse(read(game)),arm=JSON.parse(read(proc));
const tables=['ammo','guns','weapons','kinds'];
const p=Object.fromEntries(tables.map(key=>[key,JSON.parse(read('phys/'+key+'.json'))]));
for(const name of ['arms','vehicles','air','rosters','exercises'])require('./'+name+'.cjs')(g,p,arm);
for(const n of ['vf','zf','zi','uf','uq']){
    const keys=g.NAT[n].kinds;
    for(const id of keys){
        const k=g.KIND[id];
        if(!k.cost||!k.label||!k.tip||k.vh&&!g.VEH[k.vh]||k.ac&&!g.AIR[k.ac]||g.resolved[id].arms?.some(a=>!g.ARM[a]))
            throw Error('兵表引用不完整 '+id);
    }
    console.log(n,g.NAT[n].era,keys.length);
}
// 物理表由人工维护。保留既有排版，每个新条目单独占一行，重跑只替换相应条目。
function extend(f,value) {
    let text=read(f);
    const old=JSON.parse(text);
    for(const [key,group] of Object.entries(value)){
        if(JSON.stringify(group)===JSON.stringify(old[key]))continue;
        const open=Array.isArray(group)?'[':'{',close=open==='['?']':'}';
        const start=text.indexOf(open,text.indexOf('"'+key+'":'));
        let depth=1,quoted=false,end=start;
        while(depth>0 && ++end<text.length){
            const c=text[end];
            if(quoted&&c==='\\'){end++;continue;}
            if(c==='"')quoted=!quoted;
            else if(!quoted)depth+=c===open?1:c===close?-1:0;
        }
        let contents=text.slice(start+1,end).trimEnd();
        const added=[];
        if(Array.isArray(group)){
            for(const v of group.slice(old[key].length))added.push(JSON.stringify(v));
        }else for(const [id,row] of Object.entries(group)){
            const prefix=JSON.stringify(id)+':', line=prefix+JSON.stringify(row);
            if(!Object.hasOwn(old[key],id))added.push(line);
            else if(JSON.stringify(old[key][id])!==JSON.stringify(row)){
                const prev=prefix+JSON.stringify(old[key][id]);
                if(!contents.includes(prev))throw Error('物理键已由其他数据占用 '+id);
                contents=contents.replace(prev,line);
            }
        }
        if(added.length)contents+=',\n'+added.join(',\n');
        text=text.slice(0,start+1)+contents+'\n'+text.slice(end);
    }
    if(JSON.stringify(JSON.parse(text))!==JSON.stringify(value))throw Error('物理数据不一致 '+f);
    write(f,text);
}
for(const key of tables)extend('phys/'+key+'.json',p[key]);
require('./maps.cjs')(g,root);
write(game,JSON.stringify(g));
write(proc,JSON.stringify(arm));
