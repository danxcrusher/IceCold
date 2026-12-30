// node pack.js : the four light trees -> Trees.json and one shared picture Trees.png
const fs=require('fs'),L=require('../crate/lib.js');const S=1024,W=2048,out=new Float32Array(W*W*3);const names=['t1','t2','t3','t4'],trees=[];
names.forEach((n,i)=>{const t=JSON.parse(fs.readFileSync(n+'_light.json')),p=fs.readFileSync(n+'_light.rgb'),X=(i%2)*S,Y=(i>>1)*S;for(let y=0;y<S;y++)for(let x=0;x<S*3;x++)out[((Y+y)*W+X)*3+x]=p[y*S*3+x];
 const k=i?2.5:2.6,pos=[],nor=[],uv=[],tri=[];for(let v=0;v<t.pos.length;v+=3){pos.push(-t.pos[v]*k,t.pos[v+1]*k,t.pos[v+2]*k);nor.push(-t.nrm[v],t.nrm[v+1],t.nrm[v+2]);}for(let v=0;v<t.uv.length;v+=2)uv.push((X+t.uv[v]*S)/W,1-(Y+t.uv[v+1]*S)/W);for(let q=0;q<t.tri.length;q+=3)tri.push(t.tri[q],t.tri[q+2],t.tri[q+1]);
 // the trunk between knee and chest, and how far the rocks reach
 const shift=[[0,0],[-.41,.565],[-.40,-.70],[-.22,-.555]][i];for(let v=0;v<pos.length;v+=3){pos[v]-=shift[0];pos[v+2]-=shift[1];} // the trunk at chest height comes in the middle
 const cut=(h,near)=>{const c=[];for(let q=0;q<tri.length;q+=3)for(let e=0;e<3;e++){const a=3*tri[q+e],b=3*tri[q+(e+1)%3],A=pos[a+1]-h,B=pos[b+1]-h;if(A*B<0){const f=A/(A-B),x=pos[a]+(pos[b]-pos[a])*f,z=pos[a+2]+(pos[b+2]-pos[a+2])*f;if(!near||Math.hypot(x-near[0],z-near[1])<near[2])c.push([x,z]);}}return c;};
 const mid=c=>[0,1].map(e=>c.reduce((s,p)=>s+p[e],0)/c.length),far=(c,m)=>c.map(p=>Math.hypot(p[0]-m[0],p[1]-m[1])).sort((a,b)=>a-b);
 const show=[.3,.5,.7,1,1.2].map(h=>{const c=cut(h);if(!c.length)return h+': -';const m=mid(c),f=far(c,m);return h+': mid '+m.map(v=>v.toFixed(2))+' r50 '+f[f.length>>1].toFixed(2)+' max '+f[f.length-1].toFixed(2);});console.log(n,pos.length/3,'points |',show.join(' | '));
 trees.push({pos:pos.map(v=>+v.toFixed(4)),nor:nor.map(v=>+v.toFixed(3)),uv:uv.map(v=>+v.toFixed(5)),tri});});
fs.writeFileSync('Trees.json',JSON.stringify({trees}));L.writePng('Trees.png',W,W,out);
