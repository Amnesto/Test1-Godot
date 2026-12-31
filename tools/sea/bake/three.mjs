// 造型源码只用到 three 的四个小类，这里给个替身，不用装 three
export class Vector3{constructor(x=0,y=0,z=0){this.x=x;this.y=y;this.z=z}set(x,y,z){this.x=x;this.y=y;this.z=z;return this}clone(){return new Vector3(this.x,this.y,this.z)}}
export class Sphere{constructor(c,r){this.center=c;this.radius=r}}
export class BufferAttribute{constructor(a,n,nm){this.array=a;this.itemSize=n;this.normalized=!!nm;this.count=a.length/n}}
export class BufferGeometry{constructor(){this.attributes={};this.index=null}setAttribute(k,v){this.attributes[k]=v;return this}setIndex(i){this.index=Array.isArray(i)?new BufferAttribute(new Uint32Array(i),1):i;return this}}
