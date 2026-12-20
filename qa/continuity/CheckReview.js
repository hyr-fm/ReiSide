// Offline functional test for the authored HTML, in a clean Edge context.
'use strict';
const {chromium}=require('playwright'),fs=require('node:fs'),path=require('node:path'),{pathToFileURL}=require('node:url');
const assert=require('node:assert/strict');
const [file='qa/continuity/candidate/散步与日常对照.html',folder='qa/continuity/work/review',mode='full']=process.argv.slice(2);
fs.mkdirSync(folder,{recursive:true});
async function run(){
 const errors=[],requests=[];
 const browser=await chromium.launch({channel:'msedge',chromiumSandbox:true,headless:true,args:['--disable-background-networking']});
 try{
  const context=await browser.newContext({offline:true,viewport:{width:1280,height:850},deviceScaleFactor:1});
  const page=await context.newPage();page.setDefaultTimeout(10500);
  page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.log('Error:',m.text().slice(0,250))}});
  page.on('pageerror',e=>{console.log(e.message.slice(0,210));errors.push(e.message)});
  page.on('request',r=>{if(!/^(blob:|data:|file:)/.test(r.url()))requests.push(r.url())});
  const shot=async name=>page.screenshot({path:path.join(folder,name+'.png'),fullPage:true});
  const wait=async()=>page.waitForFunction(()=>ready&&!video.seeking&&video.readyState>=2,null,{timeout:10000});
  const click=async id=>page.locator('#'+id).click();
  const frame=()=>page.evaluate('frame');
  const gotoFrame=async value=>{
   await page.locator('#cursor').fill(String(value));
   await wait();await page.waitForFunction(n=>Number(document.getElementById('cursor').value)===n,value);
   assert.equal(await frame(),value);
  };
  const getState=async()=>page.evaluate('({scene,look,frame,ready,playing,duration:video.duration,rate:video.playbackRate,frames:clip.events.length})');
  const wide=async()=>assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),'horizontal overflow');
  try{
   await page.goto(pathToFileURL(path.resolve(file)).href,{timeout:35000});
   await wait();await page.waitForFunction(()=>playing&&frame>=3);
   await click('play');await gotoFrame(99);await wide();await shot('walk');
   console.log('First view',await getState());
   await click('next');await wait();assert.equal(await frame(),100);
   await click('prev');await wait();assert.equal(await frame(),99);
   await click('guides');await click('follow');await shot('guides');
   await page.locator('#rate').selectOption('0.25');
   await page.locator('#wardrobe button').nth(4).click();await wait();
   let result=await getState();assert.equal(result.frame,99);assert.equal(result.rate,.25);assert(!result.playing);
   await click('show');assert(await page.locator('dialog').isVisible());await click('closeAbout');
   await click('guides');await click('follow');
   await page.locator('#tabs button[data-k=album]').click();
   await page.waitForFunction(()=>[...document.querySelectorAll('#album img')].every(v=>v.complete&&v.naturalWidth>0));
   await shot('album');await wide();
   await page.locator('#tabs button[data-k=read]').click();await wait();
   await gotoFrame(29);await shot('reading');
   await page.setViewportSize({width:390,height:844});await page.waitForTimeout(140);
   await wide();await shot('mobile');
   await page.setViewportSize({width:1080,height:740});await page.waitForTimeout(100);await wide();
   if(mode==='full'){
    let checks=0;
    for(const slot of [0,1,2,3]){
     await page.locator('#tabs button').nth(slot).click();await wait();
     for(let look=0;look<6;look++){
      await page.locator('#wardrobe button').nth(look).click();await wait();
      const state=await getState();assert.equal(state.look,look);
      const length=[505,117,171,168][slot];
      assert.equal(state.frames,length);
      assert(Math.abs(state.duration-length*.032)<.001,'timing');
      for(const n of [1,Math.floor(length*.45),length-2]){
       await gotoFrame(n);
       const occupied=await page.evaluate('ctx.map(g=>{const b=g.getImageData(0,0,g.canvas.width,g.canvas.height).data;let n=0;for(let i=0;i<b.length;i+=4)if(b[i]<204)n++;return n})');
       assert(occupied.every(k=>k>270),'blank frame');
       checks++;
      }
      if(look===2&&slot===1){await gotoFrame(52);await shot('stop')}
      if(look===2&&slot===2){await gotoFrame(84);await shot('floor')}
     }
    }
    console.log('Timed playback checks',checks);
    await page.locator('#rate').selectOption('1');
    await gotoFrame(160);
    await click('play');await page.waitForFunction(()=>end&&!playing);
    await click('play');await page.waitForFunction(()=>playing&&frame>1&&frame<100);
    await click('play');
    await page.locator('#tabs button[data-k=album]').click();
    for(let i=0;i<6;i++){
      await page.locator('#wardrobe button').nth(i).click();
      await page.waitForFunction(()=>[...document.querySelectorAll('#album img')].every(v=>v.complete&&v.naturalWidth>0));
      assert.equal(await page.locator('#album img').count(),24);
    }
    console.log('12 poses x 2 versions x 6 appearances loaded.');
   }
   assert.deepEqual(errors,[]);assert.deepEqual(requests,[]);
   console.log('Offline replay OK. No HTTP requests. Pause, step, seek, zoom guide, wardrobe, detail, mobile and book verified.');
  }catch(e){console.log('State',await getState().catch(()=>null));await shot('failure');throw e}
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1});
