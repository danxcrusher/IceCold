// node bake.js : light mesh + bones' weights -> YetiNew.json, fur detail -> YetiNewSkin.png, YetiNewBumps.png
const F=require('./fbx.js'),fs=require('fs');const SC=2/1.711,SIZE=2048;
const g=F.find(F.read('newyeti/in/base_basic_pbr.fbx').find(n=>n.name=='Objects'),'Geometry')[0];
const P0=F.find(g,'Vertices')[0].props[0],idx=F.find(g,'PolygonVertexIndex')[0].props[0],L=F.find(g,'LayerElementUV')[0],UV=F.find(L,'UV')[0].props[0],UI=F.find(L,'UVIndex')[0].props[0];
const nV=P0.length/3,P=new Float32Array(P0.length);for(let i=0;i<nV;i++){P[3*i]=-P0[3*i]*SC;P[3*i+1]=P0[3*i+1]*SC;P[3*i+2]=P0[3*i+2]*SC}
const T=new Int32Array(idx.length);for(let i=0;i<idx.length;i+=3){T[i]=idx[i];T[i+1]=~idx[i+2];T[i+2]=idx[i+1]} // turned round, because x is mirrored
const ui=i=>i%3==0?UI[i]:i%3==1?UI[i+1]:UI[i-1];
function normals(P,T,n){const N=new Float32Array(n*3);for(let i=0;i<T.length;i+=3){const a=3*T[i],b=3*T[i+1],c=3*T[i+2];const ux=P[b]-P[a],uy=P[b+1]-P[a+1],uz=P[b+2]-P[a+2],vx=P[c]-P[a],vy=P[c+1]-P[a+1],vz=P[c+2]-P[a+2];const x=uy*vz-uz*vy,y=uz*vx-ux*vz,z=ux*vy-uy*vx;for(const v of[a,b,c]){N[v]+=x;N[v+1]+=y;N[v+2]+=z}}for(let i=0;i<N.length;i+=3){const l=Math.hypot(N[i],N[i+1],N[i+2])||1;N[i]/=l;N[i+1]/=l;N[i+2]/=l}return N}
const N=normals(P,T,nV);
// hollow places are darker: compare the surface with smoother and smoother copies of itself
const deg=new Uint32Array(nV);for(let i=0;i<T.length;i++)deg[T[i]]++;
const ao=new Float32Array(nV).fill(1);{let A=Float32Array.from(P);let done=0;for(const[k,gain]of[[6,40],[40,22],[220,10]]){for(;done<k;done++){const B=new Float32Array(A.length);for(let i=0;i<T.length;i+=3)for(let q=0;q<3;q++){const a=3*T[i+q],b=3*T[i+(q+1)%3];B[a]+=A[b];B[a+1]+=A[b+1];B[a+2]+=A[b+2]}for(let v=0;v<nV;v++)for(let c=0;c<3;c++)A[3*v+c]=0.3*A[3*v+c]+0.7*B[3*v+c]/deg[v]}
 for(let v=0;v<nV;v++){const d=(A[3*v]-P[3*v])*N[3*v]+(A[3*v+1]-P[3*v+1])*N[3*v+1]+(A[3*v+2]-P[3*v+2])*N[3*v+2];ao[v]*=d>0?Math.max(0.45,1-d*gain):Math.min(1.06,1-d*gain*0.25)}}}
// ---- light mesh
const low=JSON.parse(fs.readFileSync('newyeti/low.json'));const lp=[],lt=[];for(let i=0;i<low.pos.length;i+=3)lp.push(-low.pos[i]*SC,low.pos[i+1]*SC,low.pos[i+2]*SC);
const luv=[];for(let i=0;i<low.tri.length;i+=3)for(const k of[0,2,1]){lt.push(low.tri[i+k]);luv.push(low.uvc[2*(i+k)],low.uvc[2*(i+k)+1])}
let nl=lp.length/3;const tex=F.png('newyeti/in/texture_diffuse.png');
// ---- bones, in the numbers of the file (x is mirrored below). Left is +x there.
const J={Hips:[0,.12,.78],Spine:[0,.115,.88],Spine1:[0,.11,1.0],Spine2:[0,.13,1.13],Neck:[0,.13,1.32],Head:[0,.10,1.41],
 LeftShoulder:[.08,.14,1.27],LeftArm:[.25,.15,1.21],LeftForeArm:[.34,.165,.95],LeftHand:[.352,.075,.67],
 RightShoulder:[-.08,.14,1.27],RightArm:[-.25,.15,1.21],RightForeArm:[-.335,.14,.95],RightHand:[-.285,-.155,1.06],
 LeftUpLeg:[.115,.11,.72],LeftLeg:[.16,.085,.42],LeftFoot:[.205,.135,.10],LeftToeBase:[.275,-.02,.03],
 RightUpLeg:[-.115,.11,.72],RightLeg:[-.16,.085,.42],RightFoot:[-.205,.135,.10],RightToeBase:[-.275,-.02,.03]};
const names=Object.keys(J);const mir=v=>[-v[0]*SC,v[1]*SC,v[2]*SC];
// body parts as sausages: from, to, thickness
const top=[0,.09,1.60],lh=[.33,.05,.55],rh=[-.20,-.25,1.12];
const cap={Hips:[[0,.12,.66],J.Spine,.17],Spine:[J.Spine,J.Spine1,.18],Spine1:[J.Spine1,J.Spine2,.19],Spine2:[J.Spine2,[0,.13,1.27],.2],Neck:[J.Neck,[0,.115,1.36],.13],Head:[J.Head,top,.18]};
for(const[s,h]of[['Left',lh],['Right',rh]]){const x=s=='Left'?1:-1;cap[s+'Shoulder']=[[.12*x,.14,1.27],[.19*x,.15,1.25],.08];cap[s+'Arm']=[J[s+'Arm'],J[s+'ForeArm'],.1];cap[s+'ForeArm']=[J[s+'ForeArm'],J[s+'Hand'],.09];cap[s+'Hand']=[J[s+'Hand'],h,.08];cap[s+'UpLeg']=[J[s+'UpLeg'],J[s+'Leg'],.115];cap[s+'Leg']=[J[s+'Leg'],J[s+'Foot'],.11];cap[s+'Foot']=[[.225*x,.13,.05],J[s+'ToeBase'],.1];cap[s+'ToeBase']=[J[s+'ToeBase'],[.31*x,-.1,.03],.09]}
const near=Array.from({length:nl},()=>new Set());for(let i=0;i<lt.length;i+=3)for(let k=0;k<3;k++){near[lt[i+k]].add(lt[i+(k+1)%3]);near[lt[i+(k+1)%3]].add(lt[i+k])}
const own=new Array(nl);const blue=v=>{const c=lt.indexOf(v);const x=Math.min(2047,luv[2*c]*2048|0),y=Math.min(2047,(1-luv[2*c+1])*2048|0),q=(y*2048+x)*tex.c;return tex.d[q+2]-tex.d[q]>70};
for(let v=0;v<nl;v++){const p=[-lp[3*v]/SC,lp[3*v+1]/SC,lp[3*v+2]/SC];let b=1e9;for(const n of names){const[a,c,r]=cap[n],d=[0,1,2].map(k=>c[k]-a[k]),t=Math.max(0,Math.min(1,[0,1,2].reduce((s,k)=>s+(p[k]-a[k])*d[k],0)/d.reduce((s,x)=>s+x*x,0)));let m=Math.hypot(...[0,1,2].map(k=>p[k]-a[k]-d[k]*t))-r; if(n=='Head'&&p[2]>1.36)m-=.1;if(n.startsWith('Left')&&p[0]<-.02||n.startsWith('Right')&&p[0]>.02)m+=1;if(m<b){b=m;own[v]=n}}
 if(blue(v)&&p[2]<1.3){const s=p[0]>0?'Left':'Right';if(p[2]<.15)own[v]=p[1]<-.02?s+'ToeBase':s+'Foot';else own[v]=s+'Hand'}}
// single islands of one part inside another are mistakes: keep only the biggest piece of every part
for(let round=0;round<6;round++)for(const n of names){const seen=new Set();let big=[],parts=[];for(let v=0;v<nl;v++)if(own[v]==n&&!seen.has(v)){const st=[v],c=[];seen.add(v);while(st.length){const q=st.pop();c.push(q);for(const w of near[q])if(own[w]==n&&!seen.has(w)){seen.add(w);st.push(w)}}parts.push(c);if(c.length>big.length)big=c}for(const c of parts)if(c!=big)for(const v of c){const cnt={};for(const w of near[v])if(own[w]!=n)cnt[own[w]]=(cnt[own[w]]||0)+1;const e=Object.entries(cnt).sort((a,b)=>b[1]-a[1])[0];if(e)own[v]=e[0]}}

// A hand that touches the leg is one piece with it in the model. Cut them apart and close the holes.
{const limb=v=>{const n=own[v];return /ForeArm|Hand/.test(n)?(n.startsWith('Left')?1:2):/Arm|Shoulder/.test(n)?0:3};let cut=0;
 const T2=[],U2=[];for(let i=0;i<lt.length;i+=3){const l=[0,1,2].map(k=>limb(lt[i+k]));const bad=l.includes(3)&&(l.includes(1)||l.includes(2))||l.includes(1)&&l.includes(2);if(bad){cut++;continue}for(let k=0;k<3;k++){T2.push(lt[i+k]);U2.push(luv[2*(i+k)],luv[2*(i+k)+1])}}
 const dir=new Map();for(let i=0;i<T2.length;i+=3)for(let k=0;k<3;k++)dir.set(T2[i+k]+','+T2[i+(k+1)%3],i+k);
 const open=new Map();for(const[k,c]of dir){const[a,b]=k.split(',').map(Number);if(!dir.has(b+','+a))open.set(b,[a,c])} // walks round each hole the other way
 let holes=0;while(open.size){const st=open.keys().next().value;let q=st;const loop=[];while(open.has(q)){const[n,c]=open.get(q);open.delete(q);loop.push([q,c]);q=n}if(loop.length<3)continue;holes++;
  const m=[0,1,2].map(k=>loop.reduce((s,[v])=>s+lp[3*v+k],0)/loop.length),id=lp.length/3;lp.push(...m);own[id]=own[loop[0][0]];const red=c=>tex.d[(Math.min(2047,(1-U2[2*c+1])*2048|0)*2048+Math.min(2047,U2[2*c]*2048|0))*tex.c],uc=loop.map(l=>l[1]).sort((x,y)=>(red(y)-red(x))*(limb(loop[0][0])==3?1:-1))[0],u=[U2[2*uc],U2[2*uc+1]];
  for(let i=0;i<loop.length;i++){T2.push(loop[i][0],loop[(i+1)%loop.length][0],id);U2.push(u[0],u[1],u[0]+1e-4,u[1],u[0],u[1]+1e-4)}}
 lt.length=0;luv.length=0;for(const x of T2)lt.push(x);for(const x of U2)luv.push(x);nl=lp.length/3;console.log('cut',cut,'triangles, closed',holes,'holes');
 near.length=0;for(let v=0;v<nl;v++)near.push(new Set());for(let i=0;i<lt.length;i+=3)for(let k=0;k<3;k++){near[lt[i+k]].add(lt[i+(k+1)%3]);near[lt[i+(k+1)%3]].add(lt[i+k])}}
const LN=normals(lp,lt,nl);
// a corner is a place plus a picture spot plus a mirrored-or-not picture
const cm=new Map(),cv=[],cuv=[],ct=[],cs=[];for(let i=0;i<lt.length;i+=3){const o=2*i,s=((luv[o+2]-luv[o])*(luv[o+5]-luv[o+1])-(luv[o+4]-luv[o])*(luv[o+3]-luv[o+1]))>0?1:-1;for(let k=0;k<3;k++){const key=[lt[i+k],luv[o+2*k].toFixed(5),luv[o+2*k+1].toFixed(5),s].join();let c=cm.get(key);if(c===undefined){c=cv.length;cm.set(key,c);cv.push(lt[i+k]);cuv.push(luv[o+2*k],luv[o+2*k+1]);cs.push(s)}ct.push(c)}}
const nc=cv.length,TG=new Float32Array(nc*3);for(let i=0;i<ct.length;i+=3){const[a,b,c]=[ct[i],ct[i+1],ct[i+2]],p=q=>[lp[3*cv[q]],lp[3*cv[q]+1],lp[3*cv[q]+2]];const A=p(a),B=p(b),C=p(c),u1=cuv[2*b]-cuv[2*a],v1=cuv[2*b+1]-cuv[2*a+1],u2=cuv[2*c]-cuv[2*a],v2=cuv[2*c+1]-cuv[2*a+1],s=Math.sign(u1*v2-u2*v1)||1;for(let k=0;k<3;k++){const t=((B[k]-A[k])*v2-(C[k]-A[k])*v1)*s;for(const q of[a,b,c])TG[3*q+k]+=t}}
const tan=[];for(let c=0;c<nc;c++){const n=[0,1,2].map(k=>LN[3*cv[c]+k]);let t=[0,1,2].map(k=>TG[3*c+k]);let d=t[0]*n[0]+t[1]*n[1]+t[2]*n[2];t=t.map((x,k)=>x-n[k]*d);let l=Math.hypot(...t);if(l<1e-12){t=Math.abs(n[2])<0.9?[-n[1],n[0],0]:[1,0,0];l=Math.hypot(...t)}t=t.map(x=>x/l);
 // cross(n,t)*w must point along +v ; for the numbers here that is the sign of the picture triangle
 tan.push(...t,cs[c])}
console.log('light: places',nl,'corners',nc,'tris',ct.length/3);
// ---- pictures
const hiN=new Float32Array(SIZE*SIZE*3),hiA=new Float32Array(SIZE*SIZE),got=new Uint8Array(SIZE*SIZE);
function raster(uv,put){const x=[0,1,2].map(k=>uv[2*k]*SIZE-0.5),y=[0,1,2].map(k=>(1-uv[2*k+1])*SIZE-0.5),ar=(x[1]-x[0])*(y[2]-y[0])-(x[2]-x[0])*(y[1]-y[0]);if(!ar)return;const e=0.02;
 for(let j=Math.max(0,Math.floor(Math.min(...y)));j<=Math.min(SIZE-1,Math.ceil(Math.max(...y)));j++)for(let i=Math.max(0,Math.floor(Math.min(...x)));i<=Math.min(SIZE-1,Math.ceil(Math.max(...x)));i++){const b=((i-x[0])*(y[2]-y[0])-(x[2]-x[0])*(j-y[0]))/ar,c=((x[1]-x[0])*(j-y[0])-(i-x[0])*(y[1]-y[0]))/ar;if(b<-e||c<-e||b+c>1+e)continue;put(j*SIZE+i,1-b-c,b,c)}}
for(let i=0;i<T.length;i+=3){const q=[0,1,2].map(k=>T[i+k]);raster([0,1,2].flatMap(k=>{const w=ui(i+k);return[UV[2*w],UV[2*w+1]]}),(o,a,b,c)=>{got[o]=1;for(let k=0;k<3;k++)hiN[3*o+k]=a*N[3*q[0]+k]+b*N[3*q[1]+k]+c*N[3*q[2]+k];hiA[o]=a*ao[q[0]]+b*ao[q[1]]+c*ao[q[2]]})}
const skin=new Float32Array(SIZE*SIZE*3),bump=new Float32Array(SIZE*SIZE*3),done=new Uint8Array(SIZE*SIZE);
let flat=0,all=0;for(let i=0;i<ct.length;i+=3){const q=[ct[i],ct[i+1],ct[i+2]];raster(q.flatMap(c=>[cuv[2*c],cuv[2*c+1]]),(o,a,b,c)=>{if(!got[o])return;const w=[a,b,c],n=[0,0,0],t=[0,0,0];for(let k=0;k<3;k++)for(let m=0;m<3;m++){n[k]+=w[m]*LN[3*cv[q[m]]+k];t[k]+=w[m]*tan[4*q[m]+k]}
  const s=cs[q[0]],B=[(n[1]*t[2]-n[2]*t[1])*s,(n[2]*t[0]-n[0]*t[2])*s,(n[0]*t[1]-n[1]*t[0])*s];const h=[hiN[3*o],hiN[3*o+1],hiN[3*o+2]];let r=[t,B,n].map(v=>v[0]*h[0]+v[1]*h[1]+v[2]*h[2]);r[2]=Math.max(0.15,r[2]);const l=Math.hypot(...r);all++;if(r[2]/l>0.95)flat++;done[o]=1;for(let k=0;k<3;k++)bump[3*o+k]=r[k]/l;
  const A=Math.min(1.05,hiA[o]);const tint=[A,A**0.88,A**0.72];for(let k=0;k<3;k++)skin[3*o+k]=Math.min(255,tex.d[o*tex.c+k]*tint[k])})}
console.log('flat share',(flat/all).toFixed(2),'covered',(all/SIZE/SIZE).toFixed(2));
// spread colours a little past the edges, so no lines show at the seams
for(let it=0;it<10;it++){const add=[];for(let o=0;o<done.length;o++){if(done[o])continue;const x=o%SIZE,y=o/SIZE|0;for(const[dx,dy]of[[1,0],[-1,0],[0,1],[0,-1]]){const X=x+dx,Y=y+dy;if(X<0||Y<0||X>=SIZE||Y>=SIZE)continue;const p=Y*SIZE+X;if(done[p]){add.push(o,p);break}}}for(let i=0;i<add.length;i+=2){const o=add[i],p=add[i+1];done[o]=1;for(let k=0;k<3;k++){skin[3*o+k]=skin[3*p+k];bump[3*o+k]=bump[3*p+k]}}}
const H=SIZE/2,s1=Buffer.alloc(H*H*3),b1=Buffer.alloc(H*H*3);for(let y=0;y<H;y++)for(let x=0;x<H;x++){let c=0,s=[0,0,0],b=[0,0,0];for(const[i,j]of[[0,0],[1,0],[0,1],[1,1]]){const o=(2*y+j)*SIZE+2*x+i;if(!done[o])continue;c++;for(let k=0;k<3;k++){s[k]+=skin[3*o+k];b[k]+=bump[3*o+k]}}const q=(y*H+x)*3;if(!c){s=[205,212,226];b=[0,0,1];c=1}const l=Math.hypot(...b)||1;for(let k=0;k<3;k++){s1[q+k]=s[k]/c;b1[q+k]=Math.round((b[k]/l*0.5+0.5)*255)}}
F.save('newyeti/YetiNewSkin.png',H,H,s1);F.save('newyeti/YetiNewBumps.png',H,H,b1);
let W=own.map(n=>names.map(m=>m==n?1:0));for(let it=0;it<5;it++)W=W.map((w,v)=>{const s=w.map(x=>x*1.0);let c=1;for(const q of near[v]){const l=1;c+=l;for(let k=0;k<s.length;k++)s[k]+=W[q][k]*l}return s.map(x=>x/c)});
const bi=[],bw=[];for(const c of cv){const w=W[c].map((x,k)=>[x,k]).sort((a,b)=>b[0]-a[0]).slice(0,4).map(([x,k])=>[x<0.03?0:x,k]);const s=w.reduce((a,b)=>a+b[0],0);for(const[x,k]of w){bi.push(k);bw.push(+(x/s).toFixed(4))}}
const cnt={};own.forEach(n=>cnt[n]=(cnt[n]||0)+1);console.log(JSON.stringify(cnt));
const r5=a=>Array.from(a,x=>+x.toFixed(5));
fs.writeFileSync('newyeti/YetiNew.json',JSON.stringify({bones:names,joints:names.flatMap(n=>r5(mir(J[n]))),positions:r5(cv.flatMap(v=>[lp[3*v],lp[3*v+1],lp[3*v+2]])),normals:r5(cv.flatMap(v=>[LN[3*v],LN[3*v+1],LN[3*v+2]])),tangents:r5(tan),uvs:r5(cuv),triangles:ct,boneIndex:bi,boneWeight:bw}));
// picture of which part belongs to which bone
const pal=names.map((n,i)=>[(i*97)%200+40,(i*57+80)%200+40,(i*151+30)%200+40]);const ptex={w:names.length,h:1,c:3,d:Buffer.from(pal.flat())};const un=lt.flatMap(v=>[(names.indexOf(own[v])+.5)/names.length,.5]);
const back=[];for(let i=0;i<lp.length;i+=3)back.push(-lp[i],lp[i+1],lp[i+2]);const bt=[],bu=[];for(let i=0;i<lt.length;i+=3)for(const k of[0,2,1]){bt.push(lt[i+k]);bu.push(un[2*(i+k)],un[2*(i+k)+1])}
F.draw('newyeti/parts.png',Float32Array.from(back),Uint32Array.from(bt),Float32Array.from(bu),ptex,[0,90,180],600);
const tu=[];for(let i=0;i<lt.length;i+=3)for(const k of[0,2,1])tu.push(luv[2*(i+k)],luv[2*(i+k)+1]);F.draw('newyeti/skin.png',Float32Array.from(back),Uint32Array.from(bt),Float32Array.from(tu),F.png('newyeti/YetiNewSkin.png'),[0,90,180],600);
