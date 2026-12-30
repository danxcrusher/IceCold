// node crate.js : the crate model and the four pictures -> Crate.json (two light crates) and Crate.png (their picture)
const L=require('./lib.js'),fs=require('fs');const {dot,norm,sub,cross}=L;
// ---- shape, measured on the model (its own units; front is +z, up is +y)
const BX=.81,BZ=.84,TOP=1.82,OX=.875,OZ=.91,HIGH=1.863,IX=.54,IZ=.55,UP=1.47,LOW=.41,C=.05;
const solids=[];
function solid(lo,hi,cuts){const p=[];for(let k=0;k<3;k++){const n=[0,0,0];n[k]=1;p.push([n,hi[k]]);p.push([n.map(v=>-v),-lo[k]]);}
 for(const [n,c] of cuts){const far=n.reduce((s,v,k)=>s+(v>0?v*hi[k]:v*lo[k]),0),l=Math.hypot(...n);p.push([n.map(v=>v/l),(far-c)/l]);}solids.push(p);}
const edges=(c)=>{const r=[];for(let a=0;a<3;a++)for(let b=a+1;b<3;b++)for(const s of[1,-1])for(const t of[1,-1]){const n=[0,0,0];n[a]=s;n[b]=t;r.push([n,c]);}return r;};
solid([-BX,.02,-BZ],[BX,TOP,BZ],[[[1,0,1],.03],[[1,0,-1],.03],[[-1,0,1],.03],[[-1,0,-1],.03]]);
for(const s of[1,-1]){solid(s>0?[-IX-.02,1.64,.6]:[-IX-.02,1.64,-.875],s>0?[IX+.02,1.845,.875]:[IX+.02,1.845,-.6],[[[0,1,s],.05]]);
 solid(s>0?[.6,1.64,-IZ-.02]:[-.845,1.64,-IZ-.02],s>0?[.845,1.845,IZ+.02]:[-.6,1.845,IZ+.02],[[[s,1,0],.05]]);}
for(const s of[1,-1])for(const t of[1,-1]){const box=(ix,iz,ox,oz,a,b,c)=>solid([s>0?ix:-ox,a,t>0?iz:-oz],[s>0?ox:-ix,b,t>0?oz:-iz],c);
 const big=(y,c)=>[[[-s,y,0],c],[[0,y,-t],c]],bev=edges(C).filter(([n])=>!(n[0]==-s&&n[1]) && !(n[2]==-t&&n[1]) && !(n[0]==-s&&n[2]==-t));
 box(IX,IZ,OX,OZ,UP,HIGH,[...bev,...big(-1,.13),[[s,1,t],.085],[[s,-1,t],.085]]);
 solids.blue=(solids.blue||new Set()).add(solids.length);box(IX,IZ,OX,OZ,0,LOW,[...bev,...big(1,.15),[[s,1,t],.085]]);
 // the little pile of snow on the lower corner
 box(.56,.58,.845,.875,.3,.56,[[[-s,1,0],.2],[[0,1,-t],.2],[[s,1,0],.05],[[0,1,t],.05]]);}
const inside=(p,q,e)=>q.every(([n,d])=>dot(n,p)<d+e);
const polys=[];solids.forEach((ps,si)=>{ps.forEach(([n,d],i)=>{if(n[1]<-.75)return;const u=norm(cross(n,Math.abs(n[1])<.9?[0,1,0]:[1,0,0])),v=cross(n,u),o=n.map(k=>k*d);
 let poly=[[1,1],[-1,1],[-1,-1],[1,-1]].map(([a,b])=>o.map((k,j)=>k+u[j]*a*9+v[j]*b*9));
 ps.forEach(([m,e],j)=>{if(j==i)return;const out=[];poly.forEach((a,k)=>{const b=poly[(k+1)%poly.length],da=dot(m,a)-e,db=dot(m,b)-e;if(da<=1e-9)out.push(a);if((da<-1e-9&&db>1e-9)||(da>1e-9&&db<-1e-9))out.push(a.map((x,q)=>x+(b[q]-x)*da/(da-db)));});poly=out;});
 poly=poly.filter((a,k)=>Math.hypot(...sub(a,poly[(k+1)%poly.length]))>1e-4);if(poly.length<3)return;
 if(solids.some((q,sj)=>sj!=si&&poly.every(p=>inside(p,q,1e-6))))return;
 if(dot(cross(sub(poly[1],poly[0]),sub(poly[2],poly[0])),n)<0)poly.reverse();polys.push({n,poly,blue:solids.blue.has(si)});});});
// ---- the picture: 3 x 2 squares: four fronts, the mountains, the top. Every square shows 1.9 x 1.9 of the crate.
const N=512,VIEW=1.9,cell=[[0,0],[1,0],[2,0],[0,1],[1,1],[2,1]];// front 1..4, mountains, top
const place=(p,n,front,back,blue)=>{const a=n.map(Math.abs);if(blue&&a[1]<.8)a[1]=0;let c,u,v;if(n[1]>0&&a[1]&&a[1]>=a[0]-1e-6&&a[1]>=a[2]-1e-6){c=5;u=p[0];v=-p[2]+.93;}else if(a[2]>=a[0]-1e-6){c=n[2]>0?front:back;u=n[2]>0?p[0]:-p[0];v=p[1];}else{c=4;u=n[0]<0?p[2]:-p[2];v=p[1];}
 return[(cell[c][0]+(u+.95)/VIEW)/3,1-(cell[c][1]+(1.88-v)/VIEW)/2];};
const S=1.5/(2*OX);// the old box was 1.5 m wide
const kinds=[[0,1],[2,3]].map(([f,b])=>{const pos=[],nor=[],uv=[],tri=[];for(const{n,poly,blue}of polys){const o=pos.length/3;for(const p of poly){pos.push(-p[0]*S,p[1]*S,p[2]*S);nor.push(-n[0],n[1],n[2]);uv.push(...place(p,n,f,b,blue));}for(let i=2;i<poly.length;i++)tri.push(o,o+i,o+i-1);}return{pos:pos.map(v=>+v.toFixed(5)),nor:nor.map(v=>+v.toFixed(4)),uv:uv.map(v=>+v.toFixed(5)),tri};});
fs.writeFileSync('out/Crate.json',JSON.stringify({kinds}));console.log('triangles',kinds[0].tri.length/3,'points',kinds[0].pos.length/3);
// ---- where things are on each picture. Order: top left, top right, bottom right, bottom left
const homo=(from,to)=>{const A=[];from.forEach(([x,y],i)=>{const[X,Y]=to[i];A.push([x,y,1,0,0,0,-X*x,-X*y,X],[0,0,0,x,y,1,-Y*x,-Y*y,Y]);});for(let c=0;c<8;c++){let p=c;for(let r=c;r<8;r++)if(Math.abs(A[r][c])>Math.abs(A[p][c]))p=r;[A[c],A[p]]=[A[p],A[c]];for(let r=0;r<8;r++)if(r!=c){const f=A[r][c]/A[c][c];for(let k=c;k<9;k++)A[r][k]-=f*A[c][k];}}const h=A.map((r,i)=>r[8]/r[i]);return(x,y)=>{const w=h[6]*x+h[7]*y+1;return[(h[0]*x+h[1]*y+h[2])/w,(h[3]*x+h[4]*y+h[5])/w];};};
const rect=(a,b,lo,hi)=>[[a,hi],[b,hi],[b,lo],[a,lo]];
const F={1:{panel:[[421,316],[1204,223],[1188,1035],[426,1136]],tl:[[432,319],[546,302],[549,414],[435,430]],tr:[[1126,243],[1226,232],[1227,344],[1126,357]],br:[[1109,897],[1222,882],[1222,1015],[1111,1035]],bl:[[413,972],[565,949],[562,1109],[413,1126]]},
2:{panel:[[410,263],[1205,196],[1216,1076],[405,1143]],tl:[[426,276],[541,262],[542,374],[427,389]],tr:[[1127,205],[1233,193],[1233,295],[1127,307]],br:[[1126,924],[1241,892],[1241,1028],[1126,1053]],bl:[[387,955],[542,932],[542,1103],[388,1119]]},
3:{panel:[[424,297],[1203,226],[1191,1041],[421,1124]],tl:[[431,304],[555,290],[559,404],[434,421]],tr:[[1126,230],[1225,219],[1225,341],[1126,354]],br:[[1109,918],[1223,894],[1223,1026],[1109,1049]],bl:[[414,969],[567,948],[567,1112],[414,1128]]},
4:{panel:[[424,292],[1195,234],[1183,1010],[425,1121]],tl:[[442,317],[557,304],[560,410],[444,421]],tr:[[1126,247],[1215,234],[1215,347],[1126,359]],br:[[1115,884],[1214,856],[1214,1008],[1115,1024]],bl:[[432,965],[575,945],[577,1098],[434,1115]]},
side:{panel:[[116,167],[423,295],[421,1118],[113,881]],tl:[[94,152],[139,172],[139,269],[94,249]],tr:[[369,277],[427,305],[429,419],[369,392]],br:[[337,906],[407,967],[407,1128],[337,1075]],bl:[[99,774],[160,812],[163,939],[99,887]]}};
const out=new Float32Array(N*3*N*2*3);const pics={};for(const i of[1,2,3,4])pics[i]=L.readPng(`in/p${i}.png`);
const side=(I,q,O,In,half)=>{const pan=homo(rect(-half,half,.04,1.8),q.panel),a=O-C,b=In+.04,yu=[UP+C,HIGH-C],yl=[C,LOW-C];
 const m={tl:homo(rect(-a,-b,...yu),q.tl),tr:homo(rect(b,a,...yu),q.tr),br:homo(rect(b,a,...yl),q.br),bl:homo(rect(-a,-b,...yl),q.bl)};
 const soft=(v,lo,hi,f,g=f)=>v<lo?lo+(v-lo)*f:v>hi?hi+(v-hi)*g:v;
 return(u,v)=>{const au=Math.abs(u),up=v>UP&&au>In&&(au-In)+(v-UP)>.13,dn=v<LOW&&au>In&&(au-In)+(LOW-v)>.15;
  if(up||dn){const k=(up?'t':'b')+(u<0?'l':'r');const x=u<0?soft(u,-a,-b,.25,.5):soft(u,b,a,.5,.1),y=up?soft(v,...yu,.6,.3):soft(v,...yl,.5,.5);return L.sample(I,...m[k](x,y));}
  return L.sample(I,...pan(soft(u,-half+.01,half-.012,0),soft(v,.045,1.8,0,.35)));};};
const fill=(c,f)=>{for(let y=0;y<N;y++)for(let x=0;x<N;x++){const s=[0,0,0];for(let j=0;j<3;j++)for(let i=0;i<3;i++){const p=f((x+(i+.5)/3)/N*VIEW-.95,1.88-(y+(j+.5)/3)/N*VIEW);for(let k=0;k<3;k++)s[k]+=p[k]/9;}out.set(s,((cell[c][1]*N+y)*N*3+cell[c][0]*N+x)*3);}};
[1,2,3,4].forEach((n,i)=>fill(i,side(pics[n],F[n],OX,IX,BX)));
fill(4,side(pics[3],F.side,OZ,IZ,BZ));
// top: snow rim from the model's own picture, the middle with the drop from picture 4
{const m=L.obj('in/base.obj'),T=L.readPng('in/shaded.png'),W=1024;const r=L.raster(W,W,m.tri.map(t=>t.map(q=>m.v[q[0]])),p=>[(p[0]+.95)/VIEW*W-.5,(p[2]+.95)/VIEW*W-.5,-p[1]],(n,b)=>{const t=m.tri[n].map(q=>m.t[q[1]]);return L.sample(T,(t[0][0]*b[0]+t[1][0]*b[1]+t[2][0]*b[2])*2047,(1-(t[0][1]*b[0]+t[1][1]*b[1]+t[2][1]*b[2]))*2047);},[236,241,255]);
 const h=homo([[-BX,-BZ],[BX,-BZ],[BX,BZ],[-BX,BZ]],[[100,128],[872,38],[1203,226],[425,296]]);
 fill(5,(u,v)=>{const z=.93-v,a=L.sample({w:W,h:W,d:r.c},(u+.95)/VIEW*W-.5,(z+.95)/VIEW*W-.5),e=Math.min(1,Math.max(0,(.57-Math.max(Math.abs(u)*.97,Math.abs(z)))/.05));if(!e)return a;const b=L.sample(pics[4],...h(u,z));return a.map((k,i)=>k*(1-e)+b[i]*e);});}
L.writePng('out/Crate.png',N*3,N*2,out);
// ---- preview: both kinds from four sides, seen from the height of the game's camera
{const W=440,H=420,o=new Float32Array(W*4*H*2*3);kinds.forEach((K,k)=>[.6,2.2,3.74,5.3].forEach((yaw,j)=>{const P=[];for(let i=0;i<K.tri.length;i+=3)P.push([0,1,2].map(q=>K.tri[i+q]));const pit=k?.95:.5,A={w:N*3,h:N*2,d:out};
 const r=L.raster(W,H,P,q=>{const x=-K.pos[3*q],y=K.pos[3*q+1]-.8,z=K.pos[3*q+2],c=Math.cos(yaw),s=Math.sin(yaw),X=x*c+z*s,Z=-x*s+z*c;return[W/2+X*175,H/2-(y*Math.cos(pit)-Z*Math.sin(pit))*175,-(y*Math.sin(pit)+Z*Math.cos(pit))];},(n,b)=>{const t=P[n];const u=t.reduce((s,q,i)=>s+K.uv[2*q]*b[i],0),v=t.reduce((s,q,i)=>s+K.uv[2*q+1]*b[i],0);const nn=[-K.nor[3*t[0]],K.nor[3*t[0]+1],K.nor[3*t[0]+2]],l=.62+.42*Math.max(0,dot(nn,norm([-.4,.8,.45])));return L.sample(A,u*N*3-.5,(1-v)*N*2-.5).map(q=>q*l);},[205,215,235]);
 for(let y=0;y<H;y++)for(let x=0;x<W*3;x++)o[((k*H+y)*W*4+j*W)*3+x]=r.c[y*W*3+x];}));L.writePng('out/preview.png',W*4,H*2,o);}
// close look at one kind
{const W=900,K=kinds[1],P=[];for(let i=0;i<K.tri.length;i+=3)P.push([0,1,2].map(q=>K.tri[i+q]));const A={w:N*3,h:N*2,d:out},yaw=.6,pit=.62,c=Math.cos(yaw),s=Math.sin(yaw);
const r=L.raster(W,W,P,q=>{const x=-K.pos[3*q],y=K.pos[3*q+1]-.8,z=K.pos[3*q+2],X=x*c+z*s,Z=-x*s+z*c;return[W/2+X*390,W/2-(y*Math.cos(pit)-Z*Math.sin(pit))*390,-(y*Math.sin(pit)+Z*Math.cos(pit))];},(n,b)=>{const t=P[n];const u=t.reduce((s,q,i)=>s+K.uv[2*q]*b[i],0),v=t.reduce((s,q,i)=>s+K.uv[2*q+1]*b[i],0);const nn=[-K.nor[3*t[0]],K.nor[3*t[0]+1],K.nor[3*t[0]+2]],l=.62+.42*Math.max(0,dot(nn,norm([-.4,.8,.45])));return L.sample(A,u*N*3-.5,(1-v)*N*2-.5).map(q=>q*l);},[205,215,235]);L.writePng('out/close.png',W,W,r.c);}
