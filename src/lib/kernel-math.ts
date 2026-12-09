// Kernel math (2026-12-07 Node/Jint parity, maintenance/jint-parity-20261207): bit-for-bit copies of V8's Math.hypot (2 arguments),
// sin, cos, atan2, asin and acos built only from IEEE correctly rounded operations (+ - * /, Math.sqrt, Math.floor, comparisons),
// so Node (V8) and Jint on any host libm (Windows ucrt, Android bionic) give the same doubles. Jint's own versions call the host libm
// and differ from V8 by 1 ulp often enough to flip a chapter run after a few thousand batches.
// build-unity-training-kernel.cjs swaps Math.* for these in the two Unity bundles (esbuild inject + define). The TS sources keep Math.*,
// so the server and the TS tests still run V8's own functions; scripts/rpg/test-kernel-math.ts checks these ports equal V8 bit for bit.
// sin/cos/atan2/asin/acos follow V8 src/base/ieee754.cc (fdlibm). fdlibm reads the IEEE high word; here every such test is a value
// comparison against the double whose high word it names (highWordValue), so no typed arrays are needed.
// Range: sin/cos match V8 for |x| < 2^20*pi/2 (1647100). Beyond that V8 uses Payne-Hanek reduction; this file keeps the medium
// reduction there, which is still deterministic but not V8's value. Kernel angles stay far below it.

const TWO_M20=1/1048576;
function pow2(n:number){let v=1;for(;n>0;n--)v*=2;for(;n<0;n++)v*=.5;return v;}
// The double whose IEEE high word is h and low word is 0 (exact: scaling by powers of two).
function highWordValue(h:number){return (1+(h&0xfffff)*TWO_M20)*pow2((h>>>20)-1023);}
const TWO_M27=pow2(-27),TWO_59=pow2(59),TWO_66=pow2(66),TWO_1000=pow2(1000),TWO_42=pow2(42),MIN_NORMAL=pow2(-1022);
// Largest power of two <= v (v finite, normal, > 0).
function pow2Floor(v:number){let p=1;while(p>v)p*=.5;while(p*2<=v)p*=2;return p;}
// v with the low 32 bits of its IEEE representation cleared (fdlibm SET_LOW_WORD(v,0)); v finite, normal, > 0.
function clearLowWord(v:number){const unit=pow2Floor(v)*TWO_M20;return Math.floor(v/unit)*unit;}
// IEEE high word of a finite v >= 0 (slow; only the rare atan2 branches use it).
function highWord(v:number){
 if(v<MIN_NORMAL)return Math.floor(v*TWO_1000*TWO_42);
 const p=pow2Floor(v);let e=0;for(let q=p;q>=2;q*=.5)e++;for(let q=p;q<1;q*=2)e--;
 return (e+1023)*1048576+Math.floor((v/p-1)*1048576);
}

// Jint resolves a closure binding faster than the global Math plus a property read; hypot runs 100-700 times per batch.
const sqrt=Math.sqrt;
// V8 Math.hypot for two arguments (builtins math.tq: max scaling + Kahan sum; with two terms it is max*sqrt(1+(min/max)^2)).
// The unequal branches need no Infinity test: the ratio is 0 there, so the result is the infinite max. Every statement costs in
// Jint (about 0.7 us per call over Math.hypot), so the parameters are reused for |x|, |y| and the ratio.
export function kernelHypot(x:number,y:number):number{
 if(x<0)x=-x;if(y<0)y=-y;
 if(x>y){y/=x;return sqrt(1+y*y)*x;}
 if(y>x){x/=y;return sqrt(1+x*x)*y;}
 return hypotTie(x,y);
}
// Equal magnitudes (+0 for two zeros), or a NaN: Infinity wins over NaN as in V8.
function hypotTie(a:number,b:number){return a===b?(a===0?0:sqrt(2)*a):a===Infinity||b===Infinity?Infinity:NaN;}

// ---- sin / cos (fdlibm k_sin, k_cos, e_rem_pio2 medium path) ----
const S1=-1.66666666666666324348e-01,S2=8.33333333332248946124e-03,S3=-1.98412698298579493134e-04,S4=2.75573137070700676789e-06,
 S5=-2.50507602534068634195e-08,S6=1.58969099521155010221e-10;
const C1=4.16666666666666019037e-02,C2=-1.38888888888741095749e-03,C3=2.48015872894767294178e-05,C4=-2.75573143513906633035e-07,
 C5=2.08757232129817482790e-09,C6=-1.13596475577881948265e-11;
const INV_PIO2=6.36619772367581382433e-01,PIO2_1=1.57079632673412561417e+00,PIO2_1T=6.07710050650619224932e-11,
 PIO2_2=6.07710050630396597660e-11,PIO2_2T=2.02226624879595063154e-21,PIO2_3=2.02226624871116645580e-21,PIO2_3T=8.47842766036889956997e-32;
const NO_REDUCTION=highWordValue(0x3fe921fc),FAST_PIO2=highWordValue(0x4002d97c),NEAR_PIO2_LO=highWordValue(0x3ff921fb),
 NEAR_PIO2_HI=highWordValue(0x3ff921fc),KCOS_SMALL=highWordValue(0x3fd33333),KCOS_QX_FIXED=highWordValue(0x3fe90001),
 TWO_M16=pow2(-16),TWO_M49=pow2(-49);
// High words of n*pi/2 for n = 1..32 (fdlibm npio2_hw): an x with the same high word needs the cancellation check.
const NPIO2_HW=[0x3FF921FB,0x400921FB,0x4012D97C,0x401921FB,0x401F6A7A,0x4022D97C,0x4025FDBB,0x402921FB,0x402C463A,0x402F6A7A,0x4031475C,
 0x4032D97C,0x40346B9C,0x4035FDBB,0x40378FDB,0x403921FB,0x403AB41B,0x403C463A,0x403DD85A,0x403F6A7A,0x40407E4C,0x4041475C,0x4042106C,
 0x4042D97C,0x4043A28C,0x40446B9C,0x404534AC,0x4045FDBB,0x4046C6CB,0x40478FDB,0x404858EB,0x404921FB];
const NPIO2_LO=NPIO2_HW.map(highWordValue),NPIO2_HI=NPIO2_HW.map(h=>highWordValue(h+1));

function kSin(x:number,y:number,iy:number){
 if((x<0?-x:x)<TWO_M27)return x;
 const z=x*x,v=z*x,r=S2+z*(S3+z*(S4+z*(S5+z*S6)));
 return iy===0?x+v*(S1+z*r):x-((z*(.5*y-v*r)-y)-v*S1);
}
function kCos(x:number,y:number){
 const ax=x<0?-x:x;if(ax<TWO_M27)return 1;
 const z=x*x,r=z*(C1+z*(C2+z*(C3+z*(C4+z*(C5+z*C6)))));
 if(ax<KCOS_SMALL)return 1-(.5*z-(z*r-x*y));
 const qx=ax>=KCOS_QX_FIXED?.28125:clearLowWord(ax)*.25,hz=.5*z-qx,a=1-qx;
 return a-(hz-(z*r-x*y));
}
// x reduced to y0+y1 in [-pi/4,pi/4] plus n quarter turns; returns n, leaves y0/y1 here (no allocation per call).
let remY0=0,remY1=0;
function remPio2(x:number):number{
 const t=x<0?-x:x;let n=1,r:number,w:number,y0:number;
 if(t<FAST_PIO2){
  if(t<NEAR_PIO2_LO||t>=NEAR_PIO2_HI){r=t-PIO2_1;w=PIO2_1T;}
  else{r=t-PIO2_1-PIO2_2;w=PIO2_2T;}
  y0=r-w;
 }else{
  n=(t*INV_PIO2+.5)|0;const fn=n;r=t-fn*PIO2_1;w=fn*PIO2_1T;y0=r-w;
  if(n>=32||(t>=NPIO2_LO[n-1]&&t<NPIO2_HI[n-1])){
   const p=pow2Floor(t);
   if((y0<0?-y0:y0)<p*TWO_M16){
    let u=r;w=fn*PIO2_2;r=u-w;w=fn*PIO2_2T-((u-r)-w);y0=r-w;
    if((y0<0?-y0:y0)<p*TWO_M49){u=r;w=fn*PIO2_3;r=u-w;w=fn*PIO2_3T-((u-r)-w);y0=r-w;}
   }
  }
 }
 const y1=(r-y0)-w;
 if(x<0){remY0=-y0;remY1=-y1;return -n;}
 remY0=y0;remY1=y1;return n;
}
export function kernelSin(x:number):number{
 const ax=x<0?-x:x;if(ax<NO_REDUCTION)return kSin(x,0,0);if(!(ax<Infinity))return x-x;
 const n=remPio2(x)&3;
 return n===0?kSin(remY0,remY1,1):n===1?kCos(remY0,remY1):n===2?-kSin(remY0,remY1,1):-kCos(remY0,remY1);
}
export function kernelCos(x:number):number{
 const ax=x<0?-x:x;if(ax<NO_REDUCTION)return kCos(x,0);if(!(ax<Infinity))return x-x;
 const n=remPio2(x)&3;
 return n===0?kCos(remY0,remY1):n===1?-kSin(remY0,remY1,1):n===2?-kCos(remY0,remY1):kSin(remY0,remY1,1);
}

// ---- atan2 (fdlibm s_atan, e_atan2) ----
const ATAN_HI=[4.63647609000806093515e-01,7.85398163397448278999e-01,9.82793723247329054082e-01,1.57079632679489655800e+00],
 ATAN_LO=[2.26987774529616870924e-17,3.06161699786838301793e-17,1.39033110312309984516e-17,6.12323399573676603587e-17];
const AT0=3.33333333333329318027e-01,AT1=-1.99999999998764832476e-01,AT2=1.42857142725034663711e-01,AT3=-1.11111104054623557880e-01,
 AT4=9.09088713343650656196e-02,AT5=-7.69187620504482999495e-02,AT6=6.66107313738753120669e-02,AT7=-5.83357013379057348645e-02,
 AT8=4.97687799461593236017e-02,AT9=-3.65315727442169155270e-02,AT10=1.62858201153657823623e-02;
const PI=3.14159265358979311600e+00,PI_LO=1.2246467991473531772e-16,PIO2_HI=1.57079632679489655800e+00,PIO2_LO=6.12323399573676603587e-17,
 PIO4=7.8539816339744827900e-01,TINY=1e-300;
function atanPoly(x:number){
 const z=x*x,w=z*z;
 return z*(AT0+w*(AT2+w*(AT4+w*(AT6+w*(AT8+w*AT10)))))+w*(AT1+w*(AT3+w*(AT5+w*(AT7+w*AT9))));
}
function atanV8(x:number):number{
 const ax=x<0?-x:x;
 if(!(ax<TWO_66)){if(ax!==ax)return x+x;return x>0?ATAN_HI[3]+ATAN_LO[3]:-ATAN_HI[3]-ATAN_LO[3];}
 if(ax<.4375)return ax<TWO_M27?x:x-x*atanPoly(x);
 let id:number,t:number;
 if(ax<1.1875){if(ax<.6875){id=0;t=(2*ax-1)/(2+ax);}else{id=1;t=(ax-1)/(ax+1);}}
 else if(ax<2.4375){id=2;t=(ax-1.5)/(1+1.5*ax);}else{id=3;t=-1/ax;}
 const z=ATAN_HI[id]-((t*atanPoly(t)-ATAN_LO[id])-t);
 return x<0?-z:z;
}
export function kernelAtan2(y:number,x:number):number{
 if(x!==x||y!==y)return x+y;
 if(x===1)return atanV8(y);
 const yNeg=y<0||(y===0&&1/y<0),xNeg=x<0||(x===0&&1/x<0),m=(yNeg?1:0)|(xNeg?2:0);
 if(y===0)return m<2?y:m===2?PI+TINY:-PI-TINY;
 if(x===0)return yNeg?-PIO2_HI-TINY:PIO2_HI+TINY;
 const ax=xNeg?-x:x,ay=yNeg?-y:y;
 if(ax===Infinity){
  if(ay===Infinity)return m===0?PIO4+TINY:m===1?-PIO4-TINY:m===2?3*PIO4+TINY:-3*PIO4-TINY;
  return m===0?0:m===1?-0:m===2?PI+TINY:-PI-TINY;
 }
 if(ay===Infinity)return yNeg?-PIO2_HI-TINY:PIO2_HI+TINY;
 // k = (high word of |y| - high word of |x|) >> 20; only |y/x| outside [2^-59, 2^59] can reach the k > 60 / k < -60 branches.
 const k=ay>=ax*TWO_59||ax>=ay*TWO_59?(highWord(ay)-highWord(ax))>>20:0;
 if(k>60){const z=PIO2_HI+.5*PI_LO;return m&1?-z:z;}
 const z=xNeg&&k< -60?0:atanV8(ay/ax);
 return m===0?z:m===1?-z:m===2?PI-(z-PI_LO):(z-PI_LO)-PI;
}

// ---- asin / acos (fdlibm e_asin, e_acos) ----
const PS0=1.66666666666666657415e-01,PS1=-3.25565818622400915405e-01,PS2=2.01212532134862925881e-01,PS3=-4.00555345006794114027e-02,
 PS4=7.91534994289814532176e-04,PS5=3.47933107596021167570e-05,QS1=-2.40339491173441421878e+00,QS2=2.02094576023350569471e+00,
 QS3=-6.88283971605453293030e-01,QS4=7.70381505559019352791e-02,PIO4_HI=7.85398163397448278999e-01;
const ASIN_NEAR_ONE=highWordValue(0x3fef3333),ACOS_TINY=highWordValue(0x3c600001);
function asinRatio(t:number){
 const p=t*(PS0+t*(PS1+t*(PS2+t*(PS3+t*(PS4+t*PS5))))),q=1+t*(QS1+t*(QS2+t*(QS3+t*QS4)));
 return p/q;
}
export function kernelAsin(x:number):number{
 const ax=x<0?-x:x;
 if(!(ax<1))return ax===1?x*PIO2_HI+x*PIO2_LO:NaN;
 if(ax<.5)return ax<TWO_M27?x:x+x*asinRatio(x*x);
 const t=(1-ax)*.5,r=asinRatio(t),s=sqrt(t);let v:number;
 if(ax>=ASIN_NEAR_ONE)v=PIO2_HI-(2*(s+s*r)-PIO2_LO);
 else{const d=clearLowWord(s),c=(t-d*d)/(s+d),p=2*s*r-(PIO2_LO-2*c),q=PIO4_HI-2*d;v=PIO4_HI-(p-q);}
 return x>0?v:-v;
}
export function kernelAcos(x:number):number{
 const ax=x<0?-x:x;
 if(!(ax<1))return ax===1?(x>0?0:PI+2*PIO2_LO):NaN;
 if(ax<.5)return ax<ACOS_TINY?PIO2_HI+PIO2_LO:PIO2_HI-(x-(PIO2_LO-x*asinRatio(x*x)));
 if(x<0){const z=(1+x)*.5,s=sqrt(z),w=asinRatio(z)*s-PIO2_LO;return PI-2*(s+w);}
 const z=(1-x)*.5,s=sqrt(z),df=clearLowWord(s),c=(z-df*df)/(s+df);
 return 2*(df+(asinRatio(z)*s+c));
}
