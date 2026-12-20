// Mux constant-interval VP9 frames from WebCodecs. No external encoder, font,
// content delivery service or network resource is needed by the replay.
'use strict';
const concat=(...values)=>Buffer.concat(values);
const hex=h=>Buffer.from(h,'hex');
const uint=v=>{
  const n=Math.max(1,Math.ceil(Math.log2(v+1)/8));
  const bytes=Buffer.alloc(n);bytes.writeUIntBE(v,0,n);return bytes;
};
function size(v){
  let n=1;
  while(v>=Math.pow(2,7*n)-1)n++;
  const out=Buffer.alloc(n);out.writeUIntBE(v,0,n);
  out[0]|=1<<(8-n);return out;
}
function tag(id,...content){
  const value=concat(...content.map(v=>Buffer.isBuffer(v)?v:typeof v==='number'?uint(v):Buffer.from(v)));
  return concat(hex(id),size(value.length),value);
}
function mux(frames,width,height,ms){
  const header=tag('1a45dfa3',tag('4286',1),tag('42f7',1),tag('42f2',4),tag('42f3',8),
    tag('4282','webm'),tag('4287',4),tag('4285',2));
  const duration=Buffer.alloc(8);
  duration.writeDoubleBE(frames.length*ms);
  const info=tag('1549a966',tag('2ad7b1',1000000),tag('4489',duration),
    tag('4d80','WPF review'),tag('5741','WebCodecs'));
  const tracks=tag('1654ae6b',tag('ae',tag('d7',1),tag('73c5',1),tag('83',1),tag('9c',0),
    tag('86','V_VP9'),tag('23e383',ms*1000000),tag('e0',tag('b0',width),tag('ba',height))));
  const clusters=[],cues=[];
  let body=[],time=0,offset=info.length+tracks.length;
  function flush(){
    if(!body.length)return;
    const cluster=tag('1f43b675',tag('e7',time),...body);
    cues.push(tag('bb',tag('b3',time),tag('b7',tag('f7',1),tag('f1',offset))));
    offset+=cluster.length;
    clusters.push(cluster);body=[];
  }
  frames.forEach(([key,stamp,content],i)=>{
    if(i===0&&!key||stamp!==i*ms*1000)throw Error('Unexpected presentation order at '+i);
    if(key){flush();time=i*ms;}
    const flags=Buffer.from([0x81,0,0,key?0x80:0]);
    flags.writeInt16BE(i*ms-time,1);
    body.push(tag('a3',flags,Buffer.from(content,'base64')));
  });
  flush();
  return concat(header,tag('18538067',info,tracks,...clusters,tag('1c53bb6b',...cues)));
}
module.exports=mux;
