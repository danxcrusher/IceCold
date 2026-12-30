const fs=require('fs'),z=require('zlib');
exports.read=function(p){const d=fs.readFileSync(p),ver=d.readUInt32LE(23),big=ver>=7500;
 function node(o){let end,n;if(big){end=Number(d.readBigUInt64LE(o));n=Number(d.readBigUInt64LE(o+8));o+=24}else{end=d.readUInt32LE(o);n=d.readUInt32LE(o+4);o+=12}
  const nl=d[o];const name=d.toString('latin1',o+1,o+1+nl);o+=1+nl;if(!end)return[null,o];const props=[];
  for(let i=0;i<n;i++){const t=String.fromCharCode(d[o++]);
   if(t=='Y'){props.push(d.readInt16LE(o));o+=2}else if(t=='C'||t=='B'){props.push(d[o]);o+=1}else if(t=='I'){props.push(d.readInt32LE(o));o+=4}else if(t=='F'){props.push(d.readFloatLE(o));o+=4}else if(t=='D'){props.push(d.readDoubleLE(o));o+=8}else if(t=='L'){props.push(d.readBigInt64LE(o));o+=8}
   else if(t=='S'||t=='R'){const l=d.readUInt32LE(o);o+=4;props.push(t=='S'?d.toString('latin1',o,o+l):d.subarray(o,o+l));o+=l}
   else{const l=d.readUInt32LE(o),e=d.readUInt32LE(o+4),c=d.readUInt32LE(o+8);o+=12;let r=d.subarray(o,o+c);o+=c;if(e)r=z.inflateSync(r);const b=r.buffer.slice(r.byteOffset,r.byteOffset+r.length);
    props.push(t=='f'?new Float32Array(b):t=='d'?new Float64Array(b):t=='i'?new Int32Array(b):t=='l'?new BigInt64Array(b):new Uint8Array(b))}}
  const kids=[];while(o<end){const[k,x]=node(o);o=x;if(!k)break;kids.push(k)}return[{name,props,kids},end]}
 let o=27;const out=[];while(true){const[k,x]=node(o);o=x;if(!k)break;out.push(k)}return out};
exports.find=(n,name)=>n.kids.filter(k=>k.name==name);
// PNG
exports.png=function(p){const d=fs.readFileSync(p);let o=8,w,h,bd,ct,il,parts=[];while(o<d.length){const l=d.readUInt32BE(o),t=d.toString('latin1',o+4,o+8);if(t=='IHDR'){w=d.readUInt32BE(o+8);h=d.readUInt32BE(o+12);bd=d[o+16];ct=d[o+17];il=d[o+20]}if(t=='IDAT')parts.push(d.subarray(o+8,o+8+l));o+=12+l}
 if(bd!=8||il||![0,2,6].includes(ct))throw 'png '+[bd,ct,il];const c={0:1,2:3,6:4}[ct],r=z.inflateSync(Buffer.concat(parts)),s=w*c,a=Buffer.alloc(s*h);
 for(let y=0;y<h;y++){const f=r[y*(s+1)];for(let x=0;x<s;x++){const v=r[y*(s+1)+1+x],L=x>=c?a[y*s+x-c]:0,U=y?a[(y-1)*s+x]:0,C=x>=c&&y?a[(y-1)*s+x-c]:0;let q=0;if(f==1)q=L;else if(f==2)q=U;else if(f==3)q=(L+U)>>1;else if(f==4){const P=L+U-C,pa=Math.abs(P-L),pb=Math.abs(P-U),pc=Math.abs(P-C);q=pa<=pb&&pa<=pc?L:pb<=pc?U:C}a[y*s+x]=v+q}}
 return{w,h,c,d:a}};
const T=new Int32Array(256).map((_,n)=>{let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c});
exports.save=function(p,w,h,rgb){const s=w*3,r=Buffer.alloc((s+1)*h);for(let y=0;y<h;y++)rgb.copy(r,y*(s+1)+1,y*s,y*s+s);const ch=(t,b)=>{const q=Buffer.concat([Buffer.from(t),b]);let c=-1;for(const x of q)c=T[(c^x)&255]^(c>>>8);const o=Buffer.alloc(8+q.length);o.writeUInt32BE(b.length,0);q.copy(o,4);o.writeInt32BE(c^-1,4+q.length);return o};
 const H=Buffer.alloc(13);H.writeUInt32BE(w,0);H.writeUInt32BE(h,4);H[8]=8;H[9]=2;fs.writeFileSync(p,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),ch('IHDR',H),ch('IDAT',z.deflateSync(r)),ch('IEND',Buffer.alloc(0))]))};
// pos, tri, uv per corner -> pictures from several sides (z up, front -y)
exports.draw=function(file,pos,tri,uvc,tex,views,size){const W=size*views.length,H=size,img=Buffer.alloc(W*H*3,200);const zb=new Float32Array(W*H).fill(-1e9);
 let mn=[1e9,1e9,1e9],mx=[-1e9,-1e9,-1e9];for(let i=0;i<pos.length;i++){const k=i%3;mn[k]=Math.min(mn[k],pos[i]);mx[k]=Math.max(mx[k],pos[i])}
 const sc=size*0.92/(mx[2]-mn[2]),cx=(mn[0]+mx[0])/2,cy=(mn[1]+mx[1])/2;
 views.forEach((deg,vi)=>{const a=deg*Math.PI/180,ca=Math.cos(a),sa=Math.sin(a);const X=new Float32Array(pos.length/3),Y=new Float32Array(pos.length/3),Z=new Float32Array(pos.length/3);
  for(let i=0;i<X.length;i++){const x=pos[3*i]-cx,y=pos[3*i+1]-cy;X[i]=vi*size+size/2+(x*ca+y*sa)*sc;Z[i]=-(-x*sa+y*ca);Y[i]=size*0.96-(pos[3*i+2]-mn[2])*sc}
  for(let t=0;t<tri.length;t+=3){const A=tri[t],B=tri[t+1],C=tri[t+2];const x0=X[A],y0=Y[A],x1=X[B],y1=Y[B],x2=X[C],y2=Y[C];const ar=(x1-x0)*(y2-y0)-(x2-x0)*(y1-y0);if(!ar)continue;
   const ux=x1-x0,uy=y1-y0,uz=(Z[B]-Z[A])*sc,vx=x2-x0,vy=y2-y0,vz=(Z[C]-Z[A])*sc;let nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;const nl=Math.hypot(nx,ny,nz)||1;if(nz>0)continue; const lt=0.45+0.55*Math.max(0,(-nz*0.75-ny*-0.0+ (ny/nl)*nl*0.6)/nl);
   for(let y=Math.max(0,Math.floor(Math.min(y0,y1,y2)));y<=Math.min(H-1,Math.ceil(Math.max(y0,y1,y2)));y++)for(let x=Math.max(vi*size,Math.floor(Math.min(x0,x1,x2)));x<=Math.min(vi*size+size-1,Math.ceil(Math.max(x0,x1,x2)));x++){
    const b=((x-x0)*(y2-y0)-(x2-x0)*(y-y0))/ar,c=((x1-x0)*(y-y0)-(x-x0)*(y1-y0))/ar,a0=1-b-c;if(a0<-0.001||b<-0.001||c<-0.001)continue;const zz=a0*Z[A]+b*Z[B]+c*Z[C],p=y*W+x;if(zz<=zb[p])continue;zb[p]=zz;
    let col=[210,210,210];if(tex){const u=a0*uvc[2*t]+b*uvc[2*t+2]+c*uvc[2*t+4],v=a0*uvc[2*t+1]+b*uvc[2*t+3]+c*uvc[2*t+5];const q=(Math.min(tex.h-1,Math.max(0,Math.floor((1-v)*tex.h)))*tex.w+Math.min(tex.w-1,Math.max(0,Math.floor(u*tex.w))))*tex.c;col=[tex.d[q],tex.d[q+1],tex.d[q+2]]}
    for(let k=0;k<3;k++)img[p*3+k]=col[k]*lt}}});
 exports.save(file,W,H,img)};
