// Dumps the legacy pose table, fighter proportions and bind data to assets/data/poses.json.
// Usage: node tools/export_poses.js <legacy repo dir> <output json>
const fs=require('fs'),vm=require('vm'),path=require('path');
const [src,out]=process.argv.slice(2),rd=f=>fs.readFileSync(path.join(src,f),'utf8');
const game=rd('3_game.js'),mov=rd('3a_moves.js');
const cut=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);if(i<0||j<0)throw Error('marker '+a);return s.slice(i,j)};
// sandboxed: only the pose-building slices run, with no access to node
const code="const D2=Math.PI/180;"+cut(game,'const IX=','const WIN=')+cut(mov,'const both=','// ---------- move factory')+
 cut(mov,'const tweak=','const flur=')+cut(mov,'Object.assign(PO,{hunch','const LG=')+"out=Object.fromEntries(Object.entries(PO).map(([k,v])=>[k,Array.from(v,x=>+x.toFixed(4))]))";
const box={out:null};vm.runInNewContext(code,box,{timeout:5000});
// blade poses re-solved so the edge sweeps through the space in front of the fighter (the mocap held it upright)
Object.assign(box.out,JSON.parse(fs.readFileSync(path.join(__dirname,'cut_poses.json'),'utf8')));
fs.writeFileSync(out,JSON.stringify(box.out).replace(/\],/g,'],\n'));console.log(Object.keys(box.out).length,'poses');
