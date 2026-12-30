// obj -> the arrays thin.js wants, with y up kept
const T=process.argv[2],goal=process.argv[3];const fs=require('fs');let s=fs.readFileSync('../yeti/thin.js','utf8');
s=s.replace("const F=require('./fbx.js'),fs=require('fs');const goal=+process.argv[4];","const fs=require('fs');const goal="+goal+";const M=require('./load.js')('./"+T+"/base.obj');");
s=s.replace(/const g=F\.find[^\n]*\n/,'');s=s.replace(/const P=Float64Array[^\n]*\n/,'const P=Float64Array.from(M.v),idx=M.tv;\n').replace(/const UV=F\.find[^\n]*\n/,'const UV=M.t,UI=M.tt;\n');
s=s.replace(/const imp=v=>\{[^\n]*\n/,'const imp=v=>1;\n').replace("fs.writeFileSync(process.argv[3]","fs.writeFileSync('"+T+"_low.json'").replace(/F\.draw\([^\n]*/,'');
fs.writeFileSync('run_'+T+'.js',s);
