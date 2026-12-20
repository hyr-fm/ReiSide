// Usage: node Pack.js BASEDIR AFTERDIR [LOOKS]. Render with Record.cs first.
// Both inputs are private QA folders. The only images included are captures
// of the WPF renderer made with the fictional, disconnected test profile.
'use strict';
const path=require('node:path'),fs=require('node:fs'),crypto=require('node:crypto');
const assert=require('node:assert/strict');
const {chromium}=require('playwright'),sharp=require('sharp'),mux=require('./WebM');
const [before='baseline',after='candidate',looks='012345']=process.argv.slice(2);
const input=[before,after].map(d=>path.resolve(__dirname,d,'capture'));
const out=path.resolve(__dirname,after,'encoded');
const info=input.map(d=>JSON.parse(fs.readFileSync(path.join(d,'build.json'))));
assert.equal(info[0].version,'2.0.0.0');assert.equal(info[1].version,'2.0.1.0');
fs.mkdirSync(out,{recursive:true});
async function encode(chapter){
  const sheets=window.pictures, clips=window.clips;
  const W=512,H=380,step=32000;
  const options={codec:'vp09.00.31.08',width:W,height:H,framerate:31.25,
    hardwareAcceleration:'prefer-software',latencyMode:'quality',
    bitrate:1080000,bitrateMode:'variable',contentHint:'detail'};
  const canvas=document.createElement('canvas');canvas.width=W;canvas.height=H;
  const g=canvas.getContext('2d',{alpha:false});
  const splitter=document.createElement('canvas');
  const text=splitter.getContext('2d',{willReadFrequently:true});
  const glyphs=[],lookup=new Map(),events=[],frames=[];
  let failed;
  function b64(bytes){
    let s='';
    for(let start=0;start<bytes.length;start+=16384)
      s+=String.fromCharCode(...bytes.subarray(start,start+16384));
    return btoa(s);
  }
  const codec=new VideoEncoder({output:chunk=>{
    const bytes=new Uint8Array(chunk.byteLength);chunk.copyTo(bytes);
    frames.push([chunk.type==='key',chunk.timestamp,b64(bytes)]);
  },error:e=>{failed=String(e);}});
  codec.configure(options);
  const loaded=new Map();
  async function read(build,row){
    const [n,x,activity,y]=row, key=build+'-'+n;
    let value=loaded.get(key);
    if(!value){
      const [l,t,w,h,scale,encoded]=sheets[build][n];
      if(scale!==2)throw Error('incorrect raster scale');
      const im=new Image();im.src='data:image/png;base64,'+encoded;
      await im.decode();
      let glyph=-1,from=0;
      if(y>0){
        // Split only at a fully transparent row. The text remains an
        // uncompressed sequence of actual composited WPF pixels, including
        // any subpixel shifts in the earlier build.
        splitter.width=w;splitter.height=h;text.drawImage(im,0,0);
        const p=text.getImageData(0,0,w,h).data;
        let low=w,high=-1;
        for(let r=0;r<h;r++){
          let found=false;
          for(let c=0;c<w;c++)if(p[(r*w+c)*4+3]!==0){
            low=Math.min(low,c);high=Math.max(high,c);found=true;
          }
          if(!found&&r+t>2*y+10){from=r;break;}
        }
        if(from<=0||from>=h-12||low>=high)throw Error('caption touches artwork '+key);
        const sw=high-low+1;
        splitter.width=sw;splitter.height=from;
        text.drawImage(im,low,0,sw,from,0,0,sw,from);
        const encodedText=splitter.toDataURL('image/png').split(',')[1];
        const id=[l+low,t,sw,from,encodedText].join(',');
        if(!lookup.has(id)){
          lookup.set(id,glyphs.length);glyphs.push([l+low,t,sw,from,encodedText]);
        }
        glyph=lookup.get(id);
      }
      // Actor is always wholly contained in the central 128 x 190 DIP.
      // Any discarded pixels must be transparent, apart from the caption.
      if(l<38||l+w>294||t+from<184){
        splitter.width=w;splitter.height=h;text.drawImage(im,0,0);
        const p=text.getImageData(0,0,w,h).data;
        for(let r=from;r<h;r++)for(let c=0;c<w;c++){
          if((c+l<38||c+l>=294||r+t<184)&&p[(r*w+c)*4+3]!==0)throw Error('clip '+key);
        }
      }
      value={l,t,w,h,im,glyph,from};loaded.set(key,value);
    }
    const {l,t,w,h,im,glyph,from}=value;
    g.save();g.beginPath();g.rect(build*256,0,256,H);g.clip();
    g.drawImage(im,0,from,w,h-from,build*256+l-38,t+from-184,w,h-from);
    g.restore();
    return [x,activity,y,glyph];
  }
  for(let n=0;n<clips[0][chapter].length;n++){
    if(failed)throw Error(failed);
    g.fillStyle='#F2F6F9';g.fillRect(0,0,W,H);
    const pair=await Promise.all([0,1].map(i=>read(i,clips[i][chapter][n])));
    events.push(pair);
    const frame=new VideoFrame(canvas,{timestamp:n*step,duration:step});
    codec.encode(frame,{keyFrame:n%32===0});frame.close();
    while(codec.encodeQueueSize>8&&!failed)await new Promise(r=>setTimeout(r,2));
  }
  if(failed)throw Error(failed);
  await codec.flush();codec.close();
  if(events.length!==frames.length)throw Error('lost frames in '+chapter);
  return {frames,glyphs,events};
}
async function main(){
  const browser=await chromium.launch({channel:'msedge',headless:true,chromiumSandbox:true,
    args:['--disable-background-networking']});
  try{
    const context=await browser.newContext({offline:true});
    const page=await context.newPage();
    // The secure origin is fulfilled entirely in memory. There is no server.
    await page.route('**/*',r=>r.fulfill({status:200,contentType:'text/html',body:'<!doctype html><title>Local capture encoder</title>'}));
    for(const id of looks){
      assert(/^[0-5]$/.test(id));
      await page.goto('http://127.0.0.1:42022/codec');
      const dirs=input.map(d=>path.join(d,id));
      const clips=dirs.map(d=>JSON.parse(fs.readFileSync(path.join(d,'index.json'))));
      for(const clip of clips){
        assert.equal(+id,clip.id);assert.equal(clip.trip.length,505);assert.equal(clip.stop.length,117);
        assert.equal(clip.read.length,168);assert.equal(clip.floor.length,171);
      }
      await page.evaluate(clips=>{window.clips=clips;window.pictures=[[],[]];},clips);
      let album=[{},{}];
      for(const i of [0,1]){
        const {pictures}=clips[i];
        for(let n=0;n<pictures.length;n+=45){
          const group=pictures.slice(n,n+45).map((p,j)=>p[4]===2?[...p,fs.readFileSync(path.join(dirs[i],(n+j)+'.png')).toString('base64')]:null);
          await page.evaluate(([i,parts])=>window.pictures[i].push(...parts),[i,group]);
        }
        for(const [pose,index] of Object.entries(clips[i].album)){
          const file=path.join(dirs[i],index+'.png');
          const data=await sharp(file).webp({lossless:true,effort:3}).toBuffer();
          album[i][pose]=[...pictures[index],data.toString('base64')];
        }
      }
      const bundle={id:Number(id),info,album};
      for(const chapter of ['trip','read','stop','floor']){
        const {events,glyphs,frames}=await page.evaluate(encode,chapter);
        const video=mux(frames,512,380,32);
        bundle[chapter]={events,glyphs,video:video.toString('base64')};
        console.log('look',id,chapter,events.length,'frames,',glyphs.length,'glyph images,',Math.round(video.length/1024),'KiB VP9');
        fs.writeFileSync(path.join(out,id+'-'+chapter+'.webm'),video);
      }
      const json=JSON.stringify(bundle);
      console.log('packed',id,Math.round(json.length/1024),'KiB',crypto.createHash('sha256').update(json).digest('hex').slice(0,12));
      fs.writeFileSync(path.join(out,id+'.json'),json);
    }
  }finally{await browser.close();}
}
main().catch(e=>{console.error(e);process.exitCode=1;});
