# 给网页版复制件打的两处小改动

`kit` 里写的零件名（`cu_manx`、`ji_bux`、`ji_arcx`）只在复制件里认，和去掉 x 的那个兵种一样，只是把发髻剪短（“断发文身”）。

- `kit_hat.js` 在 `export default{plan…` 前面加一行：

```js
F.duan=h=>{const{x}=h,B0=h.old(68,70)[0],H=hair(h,[199,200,61,59],{up:0,com:1.5});if(!H)return;if(B0)x.drop(B0);fillet(h,H.bc?H.by:.034,.013,H.bc||'#7a2a22',{tail:.06})};use('duan','cu_manx ji_bux ji_arcx');
```

- `kit_blade.js` 里 `'jian ji_bu jianc'` 改成 `'jian ji_bu ji_bux jianc'`。

# 整套步骤（网页版原件不能动，先复制一份 game 目录）

1. `Bench.dll newnat units tools/ia/spec.json <复制件>`：由母本改名、换布色，并把定义抄进 `js/_ia_spec.json`。
2. 把 `_bake.js`、`bake.js`（改名 `_ia_bake.js`）和 `D:\Claude\tools\web-helpers` 里的 `_land.js` 放进复制件的 `js`，起本地服务器（能收 PUT 存文件的那个）。
3. 页面里 `A=await import('/js/_ia_bake.js')`，`A.go()` 烘兵，`await A.land(127)` 烘地图（127 是第一张新地图的编号）。
4. `Bench.dll units <存的目录>/bake <复制件> data 9`，`Bench.dll land <存的目录> data 9 1` 只打包 m1 开头的。
5. `Bench.dll newnat data tools/ia/spec.json data`：写国家、兵种、名仗、地图目录和物理表。
6. `Bench.dll physdbtest fit`：重算新兵种的人的因素。
