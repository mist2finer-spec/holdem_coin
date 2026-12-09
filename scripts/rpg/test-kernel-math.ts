// src/lib/kernel-math.ts must equal V8's Math bit for bit (2026-12-07 Node/Jint parity). The Unity bundles run these ports instead of
// Math.* (build-unity-training-kernel.cjs inject + define); the TS sources, the server and the other tests run V8's Math.*. One differing
// bit lets a bundle drift from its TS engine. If this fails after a Node upgrade, V8 changed an algorithm: port the new one and rebuild.
import test from 'node:test';import assert from 'node:assert/strict';
import {kernelAcos,kernelAsin,kernelAtan2,kernelCos,kernelHypot,kernelSin} from '../../src/lib/kernel-math';

const SAMPLES=60000,SIN_LIMIT=1647100;
// Seeded 53-bit uniform in [0,1) from two mulberry32 streams, so failures reproduce.
function rng(seed:number){
 let a=seed>>>0;
 const u32=()=>{a=(a+0x6D2B79F5)>>>0;let t=a;t=Math.imul(t^t>>>15,t|1);t^=t+Math.imul(t^t>>>7,t|61);return (t^t>>>14)>>>0;};
 return ()=>((u32()>>>5)*67108864+(u32()>>>6))/9007199254740992;}
const f64=new Float64Array(1),u32=new Uint32Array(f64.buffer);
const bits=(v:number)=>{f64[0]=v;return u32[1].toString(16).padStart(8,'0')+u32[0].toString(16).padStart(8,'0');};
function nextUp(v:number,steps:number){f64[0]=v;const lo=u32[0]+steps;u32[1]+=Math.floor(lo/4294967296);u32[0]=lo>>>0;return f64[0];}
const SPECIAL=[0,-0,1,-1,.5,-.5,Infinity,-Infinity,NaN,5e-324,-5e-324,2.2250738585072014e-308,Number.MAX_VALUE,-Number.MAX_VALUE,
 Math.PI,-Math.PI,Math.PI/2,-Math.PI/2,Math.PI/4,-Math.PI/4,3*Math.PI/4,.15,.975,-.975,.4375,.6875,1.1875,2.4375,1e-300,7.450580596923828e-9];
// Log-uniform magnitude 2^lo..2^hi with random sign.
function logUniform(r:()=>number,lo:number,hi:number){const v=Math.pow(2,lo+(hi-lo)*r())*(1+r());return r()<.5?-v:v;}
function unary(seed:number,kind:'trig'|'unit'):number[]{
 const r=rng(seed),out=[...SPECIAL];
 for(let i=0;out.length<SAMPLES;i++){
  const sign=r()<.5?-1:1;
  if(kind==='unit'){
   const pick=i%4;
   out.push(pick===0?r()*2-1:pick===1?sign*(1-Math.pow(2,-1-52*r())):pick===2?sign*(.5+(r()-.5)*1e-3):logUniform(r,-60,0));
   continue;
  }
  const pick=i%5;
  if(pick===0)out.push((r()*2-1)*[1,4,10,100,1000][(i/5|0)%5]);
  else if(pick===1)out.push(logUniform(r,-40,20));
  else{const k=1+Math.floor(r()*(pick===2?40:2000)),base=k*Math.PI/2;
   out.push(pick===4?base*(1+(r()-.5)*Math.pow(2,-20*r())):nextUp(base,Math.floor((r()-.5)*1e6)));}
 }
 return out;
}
function binary(seed:number):[number,number][]{
 const r=rng(seed),out:[number,number][]=[];
 for(const a of SPECIAL)for(const b of SPECIAL)out.push([a,b]);
 for(let i=0;out.length<SAMPLES;i++){
  const pick=i%5,a=logUniform(r,-30,30);
  if(pick===0)out.push([(r()-.5)*2000,(r()-.5)*2000]);
  else if(pick===1)out.push([a,logUniform(r,-30,30)]);
  else if(pick===2)out.push([a,a*Math.pow(2,(r()<.5?-1:1)*(55+12*r()))]);
  else if(pick===3)out.push([a,r()<.5?a:-a]);
  else out.push([logUniform(r,-1074,-1000),logUniform(r,-1074,1023)]);
 }
 return out;
}
function same(name:string,inputs:readonly unknown[],port:(v:any)=>number,v8:(v:any)=>number){
 let diff=0,first='';
 for(const v of inputs){const a=port(v),b=v8(v);if(!Object.is(a,b)){diff++;first||=`${JSON.stringify(v)}: port ${bits(a)} V8 ${bits(b)}`;}}
 assert.equal(diff,0,`${name}: ${diff}/${inputs.length} differ, first ${first}`);
}

test('kernelSin and kernelCos equal V8 Math.sin/cos (|x| < 2^20*pi/2, near n*pi/2, specials)',()=>{
 const xs=unary(11,'trig').filter(x=>!(Math.abs(x)>=SIN_LIMIT));
 same('sin',xs,kernelSin,Math.sin);same('cos',xs,kernelCos,Math.cos);
});
test('kernelAsin and kernelAcos equal V8 Math.asin/acos (dense near +-1, +-0.5, tiny, out of range)',()=>{
 const xs=[...unary(12,'unit'),1.0000000000000002,-1.0000000000000002,2,-2];
 same('asin',xs,kernelAsin,Math.asin);same('acos',xs,kernelAcos,Math.acos);
});
test('kernelHypot and kernelAtan2 equal V8 Math.hypot/atan2 for two arguments (ties, extreme ratios, subnormals, specials)',()=>{
 const ps=binary(13);
 same('hypot',ps,([a,b])=>kernelHypot(a,b),([a,b])=>Math.hypot(a,b));
 same('atan2',ps,([a,b])=>kernelAtan2(a,b),([a,b])=>Math.atan2(a,b));
});
