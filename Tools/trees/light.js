// node light.js t2 2500 : thinned tree -> a really light one with its own small picture, coloured from the full model
const fs=require('fs'),L=require('../crate/lib.js'),load=require('./load.js');const {dot,norm,sub,cross}=L;
const name=process.argv[2],goal=+process.argv[3],SIZE=+process.argv[4]||1024;
const low=JSON.parse(fs.readFileSync(name+'_low.json'));let P=[],T=[];
{const map=new Map(),id=[];for(let i=0;i<low.pos.length;i+=3){const k=[low.pos[i],low.pos[i+1],low.pos[i+2]].map(v=>Math.round(v*4000)).join();if(!map.has(k)){map.set(k,P.length);P.push([low.pos[i],low.pos[i+1],low.pos[i+2]]);}id.push(map.get(k));}
 for(let i=0;i<low.tri.length;i+=3){const t=[0,1,2].map(k=>id[low.tri[i+k]]);if(t[0]!=t[1]&&t[1]!=t[2]&&t[0]!=t[2])T.push(t);}}
const area=t=>Math.hypot(...cross(sub(P[t[1]],P[t[0]]),sub(P[t[2]],P[t[0]])))/2;
// loose crumbs go
const crumbs=(least)=>{const up=P.map((_,i)=>i),f=x=>{while(up[x]!=x)x=up[x]=up[up[x]];return x;};for(const t of T){up[f(t[1])]=f(t[0]);up[f(t[2])]=f(t[0]);}const a=new Map();for(const t of T)a.set(f(t[0]),(a.get(f(t[0]))||0)+area(t));T=T.filter(t=>a.get(f(t[0]))>least);};
crumbs(.004);const start=T.length;
// quadrics; joins are allowed even where the surface is not tidy, because nobody sees the inside of a tree
{const Q=P.map(()=>new Float64Array(10));const at=P.map(()=>new Set());T.forEach((t,i)=>{const n=cross(sub(P[t[1]],P[t[0]]),sub(P[t[2]],P[t[0]])),l=Math.hypot(...n)||1e-12,[a,b,c]=n.map(v=>v/l),d=-dot([a,b,c],P[t[0]]);const q=[a*a,a*b,a*c,a*d,b*b,b*c,b*d,c*c,c*d,d*d];for(const v of t){at[v].add(i);for(let k=0;k<10;k++)Q[v][k]+=q[k]*l;}});
 const err=(q,[x,y,z])=>Math.max(0,q[0]*x*x+2*q[1]*x*y+2*q[2]*x*z+2*q[3]*x+q[4]*y*y+2*q[5]*y*z+2*q[6]*y+q[7]*z*z+2*q[8]*z+q[9]);
 const ver=new Uint32Array(P.length),live=T.map(()=>true);let n=T.length;const heap=[];const push=e=>{let i=heap.length;heap.push(e);while(i){const p=(i-1)>>1;if(heap[p][0]<=e[0])break;heap[i]=heap[p];i=p;}heap[i]=e;};const pop=()=>{const r=heap[0],e=heap.pop();if(heap.length){let i=0;while(1){let k=2*i+1;if(k>=heap.length)break;if(k+1<heap.length&&heap[k+1][0]<heap[k][0])k++;if(heap[k][0]>=e[0])break;heap[i]=heap[k];i=k;}heap[i]=e;}return r;};
 const cand=(a,b)=>{const q=Q[a].map((v,k)=>v+Q[b][k]);const m=P[a].map((v,k)=>(v+P[b][k])/2);let best=null;for(const p of[P[a],P[b],m]){const e=err(q,p)+1e-7*Math.hypot(...sub(P[a],P[b]))**2;if(!best||e<best[0])best=[e,p];}push([best[0],a,b,ver[a],ver[b],best[1]]);};
 const seen=new Set();for(const t of T)for(let k=0;k<3;k++){const a=Math.min(t[k],t[(k+1)%3]),b=Math.max(t[k],t[(k+1)%3]),key=a*P.length+b;if(!seen.has(key)){seen.add(key);cand(a,b);}}
 let hard=.1;let kept=[];while(n>goal){if(!heap.length){if(hard<-.9||!kept.length)break;hard-=.35;kept.forEach(([a,b])=>{if(at[a].size&&at[b].size)cand(a,b);});kept=[];continue;}
  const[,a,b,va,vb,p]=pop();if(va!=ver[a]||vb!=ver[b]||!at[a].size||!at[b].size)continue;let ok=true;for(const v of[a,b]){for(const i of at[v]){const t=T[i];if(t.includes(a)&&t.includes(b))continue;const o=t.map(x=>P[x]),q=t.map(x=>x==v?p:P[x]);const n0=cross(sub(o[1],o[0]),sub(o[2],o[0])),n1=cross(sub(q[1],q[0]),sub(q[2],q[0]));const l=Math.hypot(...n0)*Math.hypot(...n1);if(l<1e-16||dot(n0,n1)<hard*l){ok=false;break;}}if(!ok)break;}
  if(!ok){kept.push([a,b]);continue;}
  P[a]=p;for(let k=0;k<10;k++)Q[a][k]+=Q[b][k];for(const i of at[b]){const t=T[i];if(t.includes(a)){for(const x of t)if(x!=b)at[x].delete(i);live[i]=false;n--;}else{t[t.indexOf(b)]=a;at[a].add(i);}}at[b].clear();ver[a]++;ver[b]++;
  const near=new Set();for(const i of at[a])for(const x of T[i])if(x!=a)near.add(x);for(const x of near){ver[x]++;}for(const x of near)cand(a,x);for(const x of near){const s=new Set();for(const i of at[x])for(const y of T[i])if(y!=x&&y!=a)s.add(y);for(const y of s)if(!near.has(y)||x<y)cand(x,y);}}
 T=T.filter((_,i)=>live[i]);}
crumbs(.003);
// nothing underneath is ever seen
const nor=t=>norm(cross(sub(P[t[1]],P[t[0]]),sub(P[t[2]],P[t[0]])));
T=T.filter(t=>{const n=nor(t),y=Math.min(...t.map(v=>P[v][1]));return !(n[1]<-.8)&&!(y<.02&&n[1]<-.3);});
// ---- smooth normals, kept apart at sharp corners by leaning on the bigger triangles
const VN=P.map(()=>[0,0,0]);T.forEach(t=>{const n=cross(sub(P[t[1]],P[t[0]]),sub(P[t[2]],P[t[0]]));for(const v of t)for(let k=0;k<3;k++)VN[v][k]+=n[k];});
// ---- cut into pieces that are nearly flat, and lay them on the picture
const N=T.map(nor),edge=new Map();T.forEach((t,i)=>{for(let k=0;k<3;k++){const a=t[k],b=t[(k+1)%3],key=Math.min(a,b)*P.length+Math.max(a,b);(edge.get(key)||edge.set(key,[]).get(key)).push(i);}});
const chart=new Int32Array(T.length).fill(-1),charts=[];const order=T.map((_,i)=>i).sort((a,b)=>area(T[b])-area(T[a]));
for(const s of order){if(chart[s]>=0)continue;const id=charts.length,c=[s];chart[s]=id;let sum=N[s].map(v=>v*area(T[s]));for(let h=0;h<c.length;h++){const t=T[c[h]];for(let k=0;k<3;k++){const a=t[k],b=t[(k+1)%3];for(const o of edge.get(Math.min(a,b)*P.length+Math.max(a,b))){if(chart[o]>=0||c.length>60)continue;const ax=norm(sum);if(dot(N[o],ax)<.62||dot(N[o],N[c[h]])<.3)continue;chart[o]=id;c.push(o);const w=area(T[o]);sum=sum.map((v,q)=>v+N[o][q]*w);}}}charts.push({c,n:norm(sum)});}
for(const q of charts){const u0=norm(cross(Math.abs(q.n[1])<.95?[0,1,0]:[1,0,0],q.n)),v0=cross(q.n,u0);let best=null;for(let a=0;a<12;a++){const c=Math.cos(a*Math.PI/24),s=Math.sin(a*Math.PI/24),u=u0.map((x,k)=>x*c+v0[k]*s),v=v0.map((x,k)=>x*c-u0[k]*s);let x0=9,x1=-9,y0=9,y1=-9;for(const i of q.c)for(const p of T[i]){const x=dot(P[p],u),y=dot(P[p],v);x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);}const A=(x1-x0+.02)*(y1-y0+.02);if(!best||A<best.A)best={A,u,v,x0,y0,w:x1-x0,h:y1-y0};}Object.assign(q,best);if(q.w<q.h){[q.u,q.v]=[q.v,q.u.map(x=>x)];[q.x0,q.y0]=[q.y0,q.x0];[q.w,q.h]=[q.h,q.w];}}
const PAD=2;charts.sort((a,b)=>b.h-a.h);const pack=s=>{let x=0,y=0,row=0;for(const q of charts){const w=Math.ceil(q.w*s)+2*PAD+1,h=Math.ceil(q.h*s)+2*PAD+1;if(w>SIZE)return false;if(x+w>SIZE){x=0;y+=row;row=0;}if(y+h>SIZE)return false;q.X=x+PAD;q.Y=y+PAD;x+=w;row=Math.max(row,h);}return true;};
let a=5,b=4000;for(let i=0;i<24;i++){const m=(a+b)/2;pack(m)?a=m:b=m;}pack(a);const SC=a;
// ---- colours: the middle of every triangle of the full model, sorted into little boxes
const M=load(name+'/base.obj'),I=L.readPng(name+'/texture_diffuse.png'),nt=M.tv.length/3,G=.022,key=(x,y,z)=>((x+2)/G|0)*40000+((y+1)/G|0)*200+((z+2)/G|0);
const pt=new Float32Array(nt*9),k0=new Int32Array(nt);for(let t=0;t<nt;t++){const[A,B,C]=[0,1,2].map(k=>3*M.tv[3*t+k]),c=[0,1,2].map(k=>(M.v[A+k]+M.v[B+k]+M.v[C+k])/3),n=norm(cross([0,1,2].map(k=>M.v[B+k]-M.v[A+k]),[0,1,2].map(k=>M.v[C+k]-M.v[A+k])));const u=[0,1,2].reduce((s,k)=>s+M.t[2*M.tt[3*t+k]],0)/3,v=[0,1,2].reduce((s,k)=>s+M.t[2*M.tt[3*t+k]+1],0)/3;const p=((Math.min(I.h-1,Math.max(0,(1-v)*I.h))|0)*I.w+(Math.min(I.w-1,Math.max(0,u*I.w))|0))*3;pt.set([...c,...n,I.d[p],I.d[p+1],I.d[p+2]],t*9);k0[t]=key(...c);}
const ord=new Int32Array(nt).map((_,i)=>i).sort((x,y)=>k0[x]-k0[y]),first=new Map();for(let i=0;i<nt;i++)if(!first.has(k0[ord[i]]))first.set(k0[ord[i]],i);
const colour=(p,n)=>{let W=0,c=[0,0,0];for(let R=1;R<=5&&W<1e-6;R+=2)for(let i=-R;i<=R;i++)for(let j=-R;j<=R;j++)for(let k=-R;k<=R;k++){const q=key(p[0]+i*G,p[1]+j*G,p[2]+k*G);let f=first.get(q);if(f===undefined)continue;for(;f<nt&&k0[ord[f]]==q;f++){const o=ord[f]*9;const nn=n[0]*pt[o+3]+n[1]*pt[o+4]+n[2]*pt[o+5];if(nn<.15)continue;const dx=pt[o]-p[0],dy=pt[o+1]-p[1],dz=pt[o+2]-p[2],h=dx*n[0]+dy*n[1]+dz*n[2],s=dx*dx+dy*dy+dz*dz-h*h;
 // close sideways counts most; what sticks out furthest is what one sees
 const w=nn*Math.exp(-s/(2*.0045*.0045*R*R)+Math.max(-2,Math.min(2,h/.02)))*(Math.abs(h)<.09*R?1:0)+1e-30;W+=w;for(let e=0;e<3;e++)c[e]+=w*pt[o+6+e];}}
 return W>1e-25?c.map(v=>v/W):null;};
const out=new Float32Array(SIZE*SIZE*3),set=new Uint8Array(SIZE*SIZE);const pos=[],nrm=[],uv=[],tri=[];
for(const q of charts){const id=new Map();for(const i of q.c){const t=T[i],X=t.map(v=>[q.X+(dot(P[v],q.u)-q.x0)*SC+.5,q.Y+(dot(P[v],q.v)-q.y0)*SC+.5]);
  t.forEach((v,k)=>{if(!id.has(v)){id.set(v,pos.length/3);pos.push(...P[v]);let n=norm(VN[v]);n=norm(n.map((x,e)=>x+.8*q.n[e]));nrm.push(...n);uv.push(X[k][0]/SIZE,X[k][1]/SIZE);}tri.push(id.get(v));});
  const A=(X[1][0]-X[0][0])*(X[2][1]-X[0][1])-(X[1][1]-X[0][1])*(X[2][0]-X[0][0]);if(Math.abs(A)<1e-9)continue;const e=.9;
  for(let y=Math.max(0,Math.floor(Math.min(...X.map(x=>x[1]))-1));y<=Math.min(SIZE-1,Math.max(...X.map(x=>x[1]))+1);y++)for(let x=Math.max(0,Math.floor(Math.min(...X.map(x=>x[0]))-1));x<=Math.min(SIZE-1,Math.max(...X.map(x=>x[0]))+1);x++){let v=((x+.5-X[0][0])*(X[2][1]-X[0][1])-(y+.5-X[0][1])*(X[2][0]-X[0][0]))/A,u=((X[1][0]-X[0][0])*(y+.5-X[0][1])-(X[1][1]-X[0][1])*(x+.5-X[0][0]))/A,w=1-u-v;const m=Math.min(u,v,w),l=Math.max(Math.hypot(X[1][0]-X[0][0],X[1][1]-X[0][1]),Math.hypot(X[2][0]-X[0][0],X[2][1]-X[0][1]),1);const slack=1.2*l/Math.abs(A);if(m<-Math.min(slack,2))continue;const o=y*SIZE+x;if(set[o]==2||(set[o]==1&&m<0))continue;
   [u,v,w]=[u,v,w].map(z=>Math.max(0,z));const s=u+v+w;const p=[0,1,2].map(k=>(P[t[0]][k]*w+P[t[1]][k]*v+P[t[2]][k]*u)/s);const c=colour(p,N[i]);if(!c)continue;out.set(c,o*3);set[o]=m>=0?2:1;}}}
// spread the colours into the empty places
for(let r=0;r<40;r++){const s2=Uint8Array.from(set);let left=0;for(let y=0;y<SIZE;y++)for(let x=0;x<SIZE;x++){const o=y*SIZE+x;if(set[o])continue;let n=0,c=[0,0,0];for(const[i,j]of[[1,0],[-1,0],[0,1],[0,-1]]){const X=x+i,Y=y+j;if(X<0||Y<0||X>=SIZE||Y>=SIZE||!set[Y*SIZE+X])continue;n++;for(let k=0;k<3;k++)c[k]+=out[(Y*SIZE+X)*3+k];}if(n){out.set(c.map(v=>v/n),o*3);s2[o]=1;}else left++;}set.set(s2);if(!left)break;}
fs.writeFileSync(name+'_light.json',JSON.stringify({pos,nrm,uv,tri}));fs.writeFileSync(name+'_light.rgb',Buffer.from(out.map(v=>Math.max(0,Math.min(255,Math.round(v))))
 .reduce((b,v,i)=>{b[i]=v;return b;},new Uint8Array(out.length))));
console.log(name,'from',start,'to',tri.length/3,'triangles',pos.length/3,'points',charts.length,'pieces, picture dots per unit',SC.toFixed(0));
// look
{const W=420,H=520,o=new Float32Array(W*4*H*3);const PT=[];for(let i=0;i<tri.length;i+=3)PT.push([tri[i],tri[i+1],tri[i+2]]);const A={w:SIZE,h:SIZE,d:out};[[0,.15],[1.57,.15],[.5,.95],[2.6,.95]].forEach(([yaw,pit],k)=>{const c=Math.cos(yaw),s=Math.sin(yaw);const r=L.raster(W,H,PT,q=>{const x=pos[3*q],y=pos[3*q+1]-.87,z=pos[3*q+2],a=x*c+z*s,b=-x*s+z*c;return[W/2+a*235,H/2-(y*Math.cos(pit)-b*Math.sin(pit))*235,-(y*Math.sin(pit)+b*Math.cos(pit))];},(n,b)=>{const t=PT[n];const g=(a,d,k)=>a[d*t[0]+k]*b[0]+a[d*t[1]+k]*b[1]+a[d*t[2]+k]*b[2];const nn=norm([0,1,2].map(k=>g(nrm,3,k))),l=.62+.42*Math.max(0,dot(nn,norm([-.4,.8,.45])));return L.sample(A,g(uv,2,0)*SIZE-.5,g(uv,2,1)*SIZE-.5).map(v=>v*l);},[110,130,165]);for(let y=0;y<H;y++)for(let x=0;x<W*3;x++)o[(y*W*4+k*W)*3+x]=r.c[y*W*3+x];});L.writePng(name+'_light.png',W*4,H,o);}
