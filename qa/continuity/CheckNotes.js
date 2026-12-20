'use strict';
const {chromium}=require('playwright'),assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),{pathToFileURL}=require('node:url');
const [input='dist-v2.0.1',out='qa/continuity/verified/notes']=process.argv.slice(2);
async function run(){
 fs.mkdirSync(out,{recursive:true});
 const browser=await chromium.launch({channel:'msedge',chromiumSandbox:true,headless:true,args:['--disable-background-networking']});
 try{
  const reports=path.join(input,'AI 试玩报告.html');
  const urls=[],errors=[];
  const ctx=await browser.newContext({offline:true,viewport:{width:1200,height:960}});
  const page=await ctx.newPage();
  page.on('request',r=>{if(/^https?:/.test(r.url()))urls.push(r.url())});
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(pathToFileURL(path.resolve(reports)).href);
  await page.locator('details').nth(1).locator('summary').click();
  assert.equal(await page.locator('img').count(),7);
  await page.waitForFunction(()=>[...document.images].every(im=>im.naturalWidth>0));
  assert.equal(await page.locator('.dots i').count(),64);
  for(const w of [1200,820,390,320]){
   await page.setViewportSize({width:w,height:920});
   await page.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}));
   await page.waitForTimeout(100);
   const geometry=await page.evaluate(()=>[innerWidth,document.documentElement.scrollWidth,document.body.offsetHeight]);
   console.log('Layout',geometry.join(' x '));
   await page.screenshot({path:path.join(out,'header-'+w+'.png')});
   if(w===1200)await page.screenshot({path:path.join(out,'all.png'),fullPage:true});
   assert(geometry[1]<=w+1,'overflow');
  }
  await page.locator('header a.jump').click();
  await page.waitForFunction(()=>document.getElementById('film')?.readyState>=2);
  assert(await page.title().then(t=>t.includes('对照')));
  assert.deepEqual(urls,[]);assert.deepEqual(errors,[]);
  console.log('Offline report, 4 widths, artwork, links, disclosure OK');
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1});
