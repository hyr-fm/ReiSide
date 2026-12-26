'use strict';
// Usage: node Assemble.js <capture label> <previous exe> <new exe> <html>.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {createHash}=require('node:crypto');
let [label='candidate',baseExe,exe,output]=process.argv.slice(2);
const dir=path.join(__dirname,label);
const pathTo=(lab,name)=>path.join(__dirname,lab,name);
baseExe=baseExe||pathTo('pristine','凌波丽桌宠.exe');exe=exe||pathTo(label,'绫波丽桌宠.exe');
output=output||pathTo(label,'散步与日常对照.html');
const hashes=[baseExe,exe].map(name=>createHash('sha256').update(fs.readFileSync(name)).digest('hex'));
const glyphs=[],photos=[],glyphMap=new Map(),photoMap=new Map();
function lookup(map,arr,entry){
  const key=JSON.stringify(entry);
  if(!map.has(key)){map.set(key,arr.length);arr.push(entry);}
  return map.get(key);
}
const looks=Array.from({length:6},(_,n)=>{
  const o=JSON.parse(fs.readFileSync(path.join(dir,'encoded',n+'.json'),'utf8'));
  assert.equal(o.id,n);assert.deepEqual(o.info.map(s=>s.sha256),hashes);
  delete o.info;
  for(const scene of ['trip','stop','read','floor']){
    const s=o[scene];
    const ids=s.glyphs.map(g=>lookup(glyphMap,glyphs,g));
    for(const pair of s.events)for(const e of pair){
      if(e[3]>=0)e[3]=ids[e[3]];
      assert.equal(e[2]>=0,e[3]>=0);
    }
    delete s.glyphs;
    const capIds=new Set(s.events.map(p=>p[1][3]).filter(k=>k>=0));
    assert.equal(capIds.size,1,'a fixed caption changed in '+scene);
    if(scene==='trip')assert(s.events.every(([a,b])=>a[0]===b[0]),'route mismatch');
    if(scene==='stop')assert(s.events.slice(46).every(p=>p[1][0]===s.events[46][1][0]),'manual stop drift');
    if(scene==='floor'){
      for(const [n,phase] of [[71,'seat'],[92,'knees'],[124,'rise'],[170,'walk']])assert.equal(s.events[n][1][1],phase);
      assert(s.events.slice(0,120).every(([a,b])=>a[0]===b[0]),'floor route mismatch');
    }
  }
  for(const book of o.album)for(const [pose,photo] of Object.entries(book))book[pose]=lookup(photoMap,photos,photo);
  return o;
});
assert.equal(new Set(looks.map(l=>l.album[1].pillow)).size,1,'night exception');
const packet=JSON.stringify({looks,glyphs,photos,hashes});
const template=fs.readFileSync(path.join(__dirname,'Review.html.in'),'utf8');
assert(!packet.includes('<'));
const html=template.replace('<!--CAPTURES-->',()=>packet);
assert(html.length>packet.length);
fs.writeFileSync(output,html);
console.log(output,Math.round(fs.statSync(output).size/1048576*10)/10+' MiB',glyphs.length+' glyph sprites',photos.length+' stills');
