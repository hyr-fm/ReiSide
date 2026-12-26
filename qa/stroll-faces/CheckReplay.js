// Offline smoke test, using only Node built-ins. This does not launch a browser.
'use strict';
const fs=require('node:fs'), vm=require('node:vm'), path=require('node:path'), assert=require('node:assert/strict');
const replay=path.join(__dirname,'绫波丽散步回放.html');
const html=fs.readFileSync(process.argv[3]||(fs.existsSync(replay)?replay:path.join(__dirname,'凌波丽散步回放.html')),'utf8');
assert(!html.includes('@@REPLAY@@')&&!/(?:https?:|\bfetch\s*\(|<link\b)/i.test(html));
const data=html.split('<script id="recording" type="application/json">')[1].split('</script>')[0];
const film=JSON.parse(data), script=html.split('<script>')[1].split('</script>')[0];
assert.equal(film.sets.length,6);
assert.equal(film.tick,32);
assert.deepEqual(film.route.filter((f,i)=>!i||film.route[i-1][1]!==f[1]).map(f=>f[1]),[0,1,2,1,3]);
assert(film.route.every((f,i)=>!i||f[0]>=film.route[i-1][0]));
const exe=process.argv[2]?path.resolve(process.argv[2]):path.join(__dirname,'..','..','dist',film.source);
// ZIP archives round filesystem dates. Compare the actual build bytes instead.
const digest=require('node:crypto').createHash('sha256').update(fs.readFileSync(exe)).digest('hex');
assert.equal(film.sha256,digest,'The recording belongs to another build');
for(const set of film.sets){
  assert.equal(set.frames.length,film.route.length);
  assert.equal(set.images.length,20);
  assert(set.frames.every(i=>Number.isInteger(i)&&i>=0&&i<set.images.length));
  assert.equal(new Set(set.frames.filter((id,i)=>film.route[i][1]===2)).size,1);
  for(const url of set.images){
    assert(url.startsWith('data:image/png;base64,'));
    const bytes=Buffer.from(url.split(',')[1],'base64');
    assert.equal(bytes.readUInt32BE(0),0x89504e47);
    assert.equal(bytes.readUInt32BE(16),film.width*film.dpi);
    assert.equal(bytes.readUInt32BE(20),film.height*film.dpi);
    assert.equal(bytes.readUInt8(25),6,'Expected RGBA PNG');
    assert.equal(bytes.toString('ascii',bytes.length-8,bytes.length-4),'IEND');
  }
}
class Element{
  constructor(tag){
    this.tagName=tag.toUpperCase(); this.style={setProperty(k,v){this[k]=v}};
    this.classList={toggle(k,v){this[k]=v}};this.dataset={};this.textContent='';this.children=[];
    this.clientWidth=1080;this.clientHeight=445;
  }
  remove(){} append(...a){this.children.push(...a)} prepend(v){this.children.unshift(v)}
  setAttribute(k,v){this[k]=v}
  getContext(){const el=this;return {clearRect(){},drawImage(img){assert(img.src);el.lastImage=img.src}}}
  querySelector(){return this.child??=new Element('span')}
}
const els={}, listeners={}, doc={hidden:false,documentElement:new Element('html'),
  getElementById(id){return els[id]??=new Element('div')},createElement(t){return new Element(t)},
  addEventListener(k,fn){listeners[k]=fn},querySelectorAll(selector){return buttons[selector]}
};
const buttons={};
for(const key of ['bg','zoom']) buttons['[data-'+key+']']=[...html.matchAll(new RegExp('data-'+key+'="([^"]+)"','g'))].map(m=>{
  const b=new Element('button');b.dataset[key]=m[1];return b;
});
const $=k=>doc.getElementById(k);
$('recording').textContent=data;$('speed').value='1';
class MockImage{
  set src(value){this.url=value;this.naturalWidth=film.width*film.dpi;this.naturalHeight=film.height*film.dpi;this.onload()}
  get src(){return this.url}
}
let next, now=0;
const ctx=vm.createContext({document:doc,window:{addEventListener:doc.addEventListener,matchMedia(){return{matches:false}}},
  Image:MockImage,performance:{now:()=>now},requestAnimationFrame(fn){next=fn;return 1},cancelAnimationFrame(){next=null}});
new vm.Script(script).runInContext(ctx);
setImmediate(()=>{
  assert.equal($('loading').hidden,true);
  assert.equal($('outfits').children.length,6);
  assert.equal($('play')['aria-label'],'暂停');
  now=2000;next(now);$('play').onclick();
  assert.equal($('play')['aria-label'],'播放');
  const i=$('seek').value;assert(i>0);
  const canvases=$('stage').children.filter(el=>el.tagName==='CANVAS');
  assert.equal(canvases.length,6);
  for(let k=0;k<6;k++){
    $('outfits').children[k].onclick();
    assert.equal($('seek').value,i);
    assert.equal(canvases[k].lastImage,film.sets[k].images[film.sets[k].frames[i]]);
  }
  $('compare').onclick();
  assert.equal(canvases.filter(c=>!c.hidden).length,6);
  const rest=film.route.findIndex(f=>f[1]===2);
  $('seek').value=rest;$('seek').oninput();
  assert.equal($('phase').textContent,'停一会儿');
  $('next').onclick();assert($('seek').value>rest);
  $('back').onclick();assert($('seek').value>=rest);
  $('compare').onclick();
  assert.equal(canvases.filter(c=>!c.hidden).length,1);
  buttons['[data-bg]'][2].onclick();assert.equal(doc.documentElement.dataset.theme,'dark');
  buttons['[data-zoom]'][0].onclick();assert.equal($('scale').textContent,'180 px');
  $('stage').clientWidth=324;listeners.resize();
  $('restart').onclick();$('speed').value='.5';now+=1000;next(now);
  assert.equal($('seek').value,Math.floor(500/film.tick));
  now+=60000;next(now);assert.equal($('seek').value,film.route.length-1);assert.equal($('play')['aria-label'],'重播');
  $('play').onclick();assert.equal($('seek').value,0);
  doc.hidden=true;listeners.visibilitychange();assert.equal($('play')['aria-label'],'播放');
  console.log('OK: 6 outfits, 120 PNGs, synchronized seeking, stepping, comparison, speed, resize, pause, replay and offline source checks.');
});
