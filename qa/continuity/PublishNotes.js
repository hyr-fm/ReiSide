// Fill a reviewed test report with real, lossless WPF stills. Refuse to
// reuse it when the evidence or recorded binary does not match the package.
'use strict';
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {createHash}=require('node:crypto');
const [old='original',label='current',dest='dist-v2.0.1']=process.argv.slice(2);
const log=(d,name)=>{
  const b=fs.readFileSync(path.join(__dirname,d,name+'.log'));
  return b.toString(b[0]===255&&b[1]===254?'utf16le':'utf8');
};
const encoded=n=>JSON.parse(fs.readFileSync(path.join(__dirname,label,'encoded',n+'.json'),'utf8'));
const knit=encoded(2),coat=encoded(4);
const image=(s,i,pose)=>'data:image/webp;base64,'+s.album[i][pose][5];
const exe=path.join(dest,'绫波丽桌宠.exe');
const digest=createHash('sha256').update(fs.readFileSync(fs.existsSync(exe)?exe:path.join(dest,'凌波丽桌宠.exe'))).digest('hex');
assert.equal(knit.info[1].sha256,digest);
assert.deepEqual(knit.info,coat.info);
for(const d of [old,label]){
  assert(log(d,'Experience').includes('32 schedules, yesterday follow-up while typing 32, fresh profiles speaking 0s, pre-pause reading 32, walked within 4s of stopping 32, focus control walks 0'));
  assert(log(d,'Experience').includes('32s | early resolution | listen | 昨天'));
  assert(log(d,'Experience').includes('Quiet hour | speech seconds 0, changes 29, walks 4, reading 7'));
  assert(log(d,'Speech').includes('360 scenes, 11912 ticks'));
  assert(log(d,'Desktop').includes('Native trips 12, ticks 6048, speech ticks 2052'));
}
assert(log(old,'Speech').includes('306 moved')&&log(old,'Speech').includes('2246/2872'));
assert(log(label,'Speech').includes(' 0 moved')&&log(label,'Speech').includes(' 0/2872'));
assert(log(label,'Stop').includes('midstep 132, closed steps 132'));
assert(log(old,'Floor').includes('largest change down 91.00, up 90.00'));
assert(log(label,'Floor').includes('five-panel descents 12, rises 12, caption shifts 0, largest change down 21.00, up 21.00'));
assert(log(label,'Desktop').includes('largest Y span 0.0000, horizontal attachment error 0.0000'));
assert(log(label,'Seams').includes('over a square DIP in 0 frames'));
assert(log(label,'Range').includes('21100 sampled layouts')&&log(label,'Range').includes('0 clips, 0 moves, 0 internal clips'));
assert(log(label,'Path').includes('96 contacts')&&log(label,'Path').includes('0.152 DIP'));
assert(log(label,'Practice').includes('shifted 0')&&log(label,'Migration').includes('affection 35.5'));
const dict={read:image(knit,1,'read'),knitStand:image(knit,0,'stand'),knitBefore:image(knit,0,'walk'),knitAfter:image(knit,1,'walk'),
 coatStand:image(coat,0,'stand'),coatBefore:image(coat,0,'walk'),coatAfter:image(coat,1,'walk'),
 oldHash:knit.info[0].sha256,newHash:digest,dots:'<i></i>'.repeat(32)};
const doc=fs.readFileSync(path.join(__dirname,'Report.html.in'),'utf8').replace(/\{\{(\w+)\}\}/g,(_,k)=>{assert(k in dict);return dict[k]});
fs.writeFileSync(path.join(dest,'AI 试玩报告.html'),doc,'utf8');
console.log('Report created with verified release and two wardrobe examples.');
