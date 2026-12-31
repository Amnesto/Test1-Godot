// 在系统里现成的 Node（VS Code 自带）里把网页版的海战表原样读进来：只读，不改网页版一个字节。
// 网页版的模块里只有画面那几个要 three；这里给一个什么都不做的替身，表本身用不到它
import { registerHooks } from 'node:module';
import { pathToFileURL } from 'node:url';
export const WEB = (process.env.WEB || 'D:/Claude/Test1-main/game/js').replace(/\\/g, '/');
const FAKE = 'data:text/javascript,' + encodeURIComponent(`const h={get:(t,k)=>k===Symbol.toPrimitive?()=>0:k==='prototype'?t.prototype:P,apply:()=>P,construct:()=>P};function F(){}const P=new Proxy(F,h);export default P;` + ['BufferGeometry','BufferAttribute','Sphere','Vector3','Vector2','Vector4','Color','Matrix4','Matrix3','Quaternion','Euler','Box3','Object3D','Group','Mesh','InstancedMesh','InstancedBufferGeometry','InstancedBufferAttribute','ShaderMaterial','RawShaderMaterial','MeshBasicMaterial','MeshLambertMaterial','DataTexture','CanvasTexture','Texture','Points','LineSegments','WebGLRenderTarget','Scene','Raycaster','Plane','Frustum','UniformsUtils','MathUtils'].map(k => `export const ${k}=P;`).join(''));
registerHooks({
  resolve(s, c, next) { if (s === 'three' || s.startsWith('three/')) return { url: FAKE, format: 'module', shortCircuit: true }; const r = next(s, c); return r.url.startsWith(pathToFileURL(WEB).href) ? { ...r, format: 'module' } : r; },
});
globalThis.window ??= globalThis; globalThis.document ??= { createElement: () => ({ getContext: () => null, style: {} }), addEventListener() {}, querySelector: () => null, body: {} }; globalThis.location ??= { search: '', href: '', hash: '' }; globalThis.localStorage ??= { getItem: () => null, setItem() {} }; globalThis.addEventListener ??= () => {}; globalThis.matchMedia ??= () => ({ matches: false, addEventListener() {} });
export const imp = f => import(pathToFileURL(`${WEB}/${f}.js`).href);
