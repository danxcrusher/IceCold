// node thin.js in.fbx out.bin triangles : fewer triangles, picture coordinates kept (half-edge collapses, seams only along seams)
const F=require('./fbx.js'),fs=require('fs');const goal=+process.argv[4];
const g=F.find(F.read(process.argv[2]).find(n=>n.name=='Objects'),'Geometry')[0];
const P=Float64Array.from(F.find(g,'Vertices')[0].props[0]),idx=F.find(g,'PolygonVertexIndex')[0].props[0],L=F.find(g,'LayerElementUV')[0];
const UV=F.find(L,'UV')[0].props[0],UI=F.find(L,'UVIndex')[0].props[0];
const nT=idx.length/3,nV=P.length/3,tv=new Int32Array(idx.length),tw=Int32Array.from(UI);for(let i=0;i<idx.length;i++)tv[i]=idx[i]<0?~idx[i]:idx[i];
// welded picture corners: same vertex and same uv = same corner
{const m=new Map();for(let i=0;i<tw.length;i++){const k=tv[i]+':'+UV[2*tw[i]].toFixed(6)+':'+UV[2*tw[i]+1].toFixed(6);let w=m.get(k);if(w===undefined){w=tw[i];m.set(k,w)}tw[i]=w}console.log('verts',nV,'corners',m.size,'tris',nT)}
const vt=Array.from({length:nV},()=>[]);for(let i=0;i<tv.length;i++)vt[tv[i]].push(i/3|0);
const alive=new Uint8Array(nT).fill(1),dead=new Uint8Array(nV),Q=new Float64Array(nV*10),ver=new Uint32Array(nV);
const zmax=1.711;const imp=v=>{const x=P[3*v],y=P[3*v+1],z=P[3*v+2];return z>1.38&&y<-0.02?+(process.argv[5]||5):z>1.38?1.5:1};
function plane(v,a,b,c,d,w){const q=v*10;Q[q]+=w*a*a;Q[q+1]+=w*a*b;Q[q+2]+=w*a*c;Q[q+3]+=w*a*d;Q[q+4]+=w*b*b;Q[q+5]+=w*b*c;Q[q+6]+=w*b*d;Q[q+7]+=w*c*c;Q[q+8]+=w*c*d;Q[q+9]+=w*d*d}
function nrm(a,b,c){const ux=P[3*b]-P[3*a],uy=P[3*b+1]-P[3*a+1],uz=P[3*b+2]-P[3*a+2],vx=P[3*c]-P[3*a],vy=P[3*c+1]-P[3*a+1],vz=P[3*c+2]-P[3*a+2];return[uy*vz-uz*vy,uz*vx-ux*vz,ux*vy-uy*vx]}
const ew=new Map();
for(let t=0;t<nT;t++){const a=tv[3*t],b=tv[3*t+1],c=tv[3*t+2],n=nrm(a,b,c),l=Math.hypot(...n);if(!l)continue;const nx=n[0]/l,ny=n[1]/l,nz=n[2]/l,d=-(nx*P[3*a]+ny*P[3*a+1]+nz*P[3*a+2]);for(const v of[a,b,c])plane(v,nx,ny,nz,d,l*imp(v));
 for(let k=0;k<3;k++){const i=3*t+k,j=3*t+(k+1)%3,A=tv[i],B=tv[j],lo=Math.min(A,B),hi=Math.max(A,B),key=lo*nV+hi,wl=A==lo?tw[i]:tw[j],wh=A==lo?tw[j]:tw[i];const o=ew.get(key);if(!o)ew.set(key,[wl,wh,nx,ny,nz]);else if(o[0]!=wl||o[1]!=wh){ // seam: keep it straight
   const ex=P[3*hi]-P[3*lo],ey=P[3*hi+1]-P[3*lo+1],ez=P[3*hi+2]-P[3*lo+2],el=ex*ex+ey*ey+ez*ez;let px=ey*nz-ez*ny,py=ez*nx-ex*nz,pz=ex*ny-ey*nx;const pl=Math.hypot(px,py,pz)||1;px/=pl;py/=pl;pz/=pl;const dd=-(px*P[3*lo]+py*P[3*lo+1]+pz*P[3*lo+2]);plane(lo,px,py,pz,dd,el*0.6);plane(hi,px,py,pz,dd,el*0.6)}}}
ew.clear();
const err=(v,u)=>{const x=P[3*u],y=P[3*u+1],z=P[3*u+2];let e=0;for(const w of[v,u]){const q=w*10;e+=Q[q]*x*x+2*Q[q+1]*x*y+2*Q[q+2]*x*z+2*Q[q+3]*x+Q[q+4]*y*y+2*Q[q+5]*y*z+2*Q[q+6]*y+Q[q+7]*z*z+2*Q[q+8]*z+Q[q+9]}return Math.max(0,e)+1e-12*((P[3*v]-x)**2+(P[3*v+1]-y)**2+(P[3*v+2]-z)**2)};
// heap
let hc=[],hv=[],hu=[],hs=[];function push(c,v,u,s){let i=hc.length;hc.push(0);hv.push(0);hu.push(0);hs.push(0);while(i){const p=(i-1)>>1;if(hc[p]<=c)break;hc[i]=hc[p];hv[i]=hv[p];hu[i]=hu[p];hs[i]=hs[p];i=p}hc[i]=c;hv[i]=v;hu[i]=u;hs[i]=s}
function pop(){const r=[hc[0],hv[0],hu[0],hs[0]];const c=hc.pop(),v=hv.pop(),u=hu.pop(),s=hs.pop(),n=hc.length;if(n){let i=0;while(true){let k=2*i+1;if(k>=n)break;if(k+1<n&&hc[k+1]<hc[k])k++;if(hc[k]>=c)break;hc[i]=hc[k];hv[i]=hv[k];hu[i]=hu[k];hs[i]=hs[k];i=k}hc[i]=c;hv[i]=v;hu[i]=u;hs[i]=s}return r}
const ring=v=>{const s=new Set();for(const t of vt[v])if(alive[t])for(let k=0;k<3;k++)if(tv[3*t+k]!=v)s.add(tv[3*t+k]);return s};
function best(v){let b=1e30,bu=-1;const r=ring(v);const cand=[];for(const u of r)cand.push([err(v,u),u]);cand.sort((a,b)=>a[0]-b[0]);for(const[c,u]of cand)if(ok(v,u,r)){push(c,v,u,ver[v]);return}}
function ok(v,u,r){const map=new Map();let shared=0;for(const t of vt[v]){if(!alive[t])continue;let wv=-1,wu=-1;for(let k=0;k<3;k++){if(tv[3*t+k]==v)wv=tw[3*t+k];if(tv[3*t+k]==u)wu=tw[3*t+k]}if(wu<0)continue;shared++;if(map.has(wv)&&map.get(wv)!=wu)return null;map.set(wv,wu)}
 if(shared!=2)return null;let common=0;const ru=ring(u);for(const x of r)if(ru.has(x))common++;if(common!=2)return null;
 for(const t of vt[v]){if(!alive[t])continue;const o=3*t;if(tv[o]==u||tv[o+1]==u||tv[o+2]==u)continue;let i=0;while(tv[o+i]!=v)i++;if(!map.has(tw[o+i]))return null;const a=nrm(tv[o],tv[o+1],tv[o+2]),b=nrm(tv[o]==v?u:tv[o],tv[o+1]==v?u:tv[o+1],tv[o+2]==v?u:tv[o+2]);const la=Math.hypot(...a),lb=Math.hypot(...b);if(lb<1e-14||(a[0]*b[0]+a[1]*b[1]+a[2]*b[2])<0.25*la*lb)return null;
  // no picture triangle may turn over
  const W=[0,1,2].map(k=>tw[o+k]),W2=W.map((w,k)=>k==i?map.get(w):w),A=q=>(UV[2*q[1]]-UV[2*q[0]])*(UV[2*q[2]+1]-UV[2*q[0]+1])-(UV[2*q[2]]-UV[2*q[0]])*(UV[2*q[1]+1]-UV[2*q[0]+1]);if(A(W)*A(W2)<0)return null;
  // no needles
  let m=0;const p=[0,1,2].map(k=>k==i?u:tv[o+k]);for(let k=0;k<3;k++){const a=p[k],b=p[(k+1)%3];m=Math.max(m,(P[3*a]-P[3*b])**2+(P[3*a+1]-P[3*b+1])**2+(P[3*a+2]-P[3*b+2])**2)}if(lb/m<0.03&&lb/m<la/ m*0.5)return null}
 return map}
let left=nT;for(let v=0;v<nV;v++)best(v);console.log('start',hc.length);
while(left>goal&&hc.length){const[c,v,u,s]=pop();if(dead[v]||s!=ver[v])continue;if(dead[u]){ver[v]++;best(v);continue}const r=ring(v),map=ok(v,u,r);if(!map){ver[v]++;best(v);continue}
 for(const t of vt[v]){if(!alive[t])continue;const o=3*t;if(tv[o]==u||tv[o+1]==u||tv[o+2]==u){alive[t]=0;left--;continue}for(let k=0;k<3;k++)if(tv[o+k]==v){tw[o+k]=map.get(tw[o+k]);tv[o+k]=u}vt[u].push(t)}
 dead[v]=1;for(let k=0;k<10;k++)Q[u*10+k]+=Q[v*10+k];vt[u]=vt[u].filter(t=>alive[t]);vt[v]=null;for(const x of r){if(dead[x])continue;vt[x]=vt[x].filter(t=>alive[t]);ver[x]++;best(x)}}
console.log('left',left,'heap',hc.length);
const vm=new Map(),pos=[],tri=[],uvc=[];for(let t=0;t<nT;t++)if(alive[t])for(let k=0;k<3;k++){const v=tv[3*t+k],w=tw[3*t+k];if(!vm.has(v)){vm.set(v,pos.length/3);pos.push(P[3*v],P[3*v+1],P[3*v+2])}tri.push(vm.get(v));uvc.push(UV[2*w],UV[2*w+1])}
fs.writeFileSync(process.argv[3],JSON.stringify({pos,tri,uvc}));
F.draw(process.argv[3].replace('.json','.png'),Float32Array.from(pos),Uint32Array.from(tri),Float32Array.from(uvc),F.png('newyeti/in/texture_diffuse.png'),[0,90,180],600);
