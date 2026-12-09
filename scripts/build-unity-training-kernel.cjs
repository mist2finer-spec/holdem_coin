const fs=require('fs'),path=require('path'),crypto=require('crypto');
const repo=path.resolve(__dirname,'..'),requireMini=require('module').createRequire(path.join(repo,'mini-services/poker-server/package.json'));
// Two Unity kernel bundles since the 2026-12-07 cleanup 4 (same esbuild options, same protocol and globals):
// TrainingCombatKernel = the tutorial stage on the mount engine (+ the mount/boss boots the tests use), ChapterCombatKernel = the chapter run.
const BUNDLES=[
 {entry:'src/lib/training-client-kernel.ts',name:'TrainingCombatKernel'},
 {entry:'src/lib/chapter-client-kernel.ts',name:'ChapterCombatKernel'},
 {entry:'src/lib/story-client-kernel.ts',name:'StoryCombatKernel'},// the story fields (yujin dream, maintenance/tutorial-yujin-20261209 K3)
];
// Node/Jint parity (2026-12-07, maintenance/jint-parity-20261207): Jint computes hypot/sin/cos/atan2/asin/acos with the host libm and
// differs from V8 by 1 ulp, which flips chapter runs. The bundles call kernel-math.ts instead (bit-for-bit V8 ports built from
// correctly rounded operations); the TS sources keep Math.*, so the server and TS tests still use V8's own functions.
const KERNEL_MATH=path.join(repo,'src/lib/kernel-math.ts');
const MATH_SWAP={'Math.hypot':'kernelHypot','Math.sin':'kernelSin','Math.cos':'kernelCos','Math.atan2':'kernelAtan2','Math.asin':'kernelAsin',
 'Math.acos':'kernelAcos'};
// Math members whose results are exact or correctly rounded (the same bits in V8 and Jint). Anything else, and **, fails the build.
const EXACT_MATH=new Set(['abs','ceil','floor','round','trunc','sign','min','max','sqrt','imul','clz32','fround','PI','E','LN2','LN10','LOG2E',
 'LOG10E','SQRT2','SQRT1_2']);
function inexactMath(raw){
 const bad=new Set();
 for(const m of raw.matchAll(/\bMath\b(?:\s*\.\s*(\w+))?/g))if(!m[1]||!EXACT_MATH.has(m[1]))bad.add(m[0]);
 if(raw.includes('**'))bad.add('**');
 return [...bad];
}
// kernelHypot is the two-argument hypot: every Math.hypot in a bundled source must be a call with exactly two plain arguments.
// esbuild's define also rewrites Math["hypot"](...) and Math . hypot(...), so computed or optional access to Math fails outright,
// the search allows spaces around the dot, and a spread argument fails (its comma count says nothing about the real arity).
// Comments are dropped first (a // inside a string only shortens what is scanned).
function hypotArity(file,source){
 const text=source.replace(/\/\*[\s\S]*?\*\//g,'').replace(/\/\/.*$/gm,''),errors=[],line=i=>text.slice(0,i).split('\n').length;
 for(const m of text.matchAll(/\bMath\s*(\?\.|\[)/g))errors.push(file+':'+line(m.index)+' computed or optional access to Math');
 for(const m of text.matchAll(/\bMath\s*\.\s*hypot\b/g)){
  let i=m.index+m[0].length,depth=0,commas=0,empty=true,start;
  while(/\s/.test(text[i]||''))i++;
  if(text[i]!=='('){errors.push(file+':'+line(m.index)+' Math.hypot not called');continue;}
  for(start=++i;i<text.length;i++){const c=text[i];
   if(c==='('||c==='['||c==='{')depth++;else if(c===')'||c===']'||c==='}'){if(depth===0)break;depth--;}
   else if(c===','&&depth===0)commas++;else if(!/\s/.test(c))empty=false;}
  if(text.slice(start,i).includes('...'))errors.push(file+':'+line(m.index)+' Math.hypot with a spread argument');
  else if(empty||commas!==1)errors.push(file+':'+line(m.index)+' Math.hypot needs exactly 2 arguments');
 }
 return errors;
}
(async()=>{
 const check=process.argv.includes('--check'),results=[];
 for(const bundle of BUNDLES){
  const {outputFiles,metafile}=await requireMini('esbuild').build({entryPoints:[path.join(repo,bundle.entry)],bundle:true,write:false,platform:'browser',
   format:'iife',target:'es2020',minify:true,metafile:true,inject:[KERNEL_MATH],define:MATH_SWAP});
  const raw=outputFiles[0].text,sha256=crypto.createHash('sha256').update(raw).digest('hex');
  const scripts=Object.keys(metafile.inputs).filter(f=>/\.[cm]?[jt]sx?$/.test(f)&&path.join(repo,f)!==KERNEL_MATH);
  const arity=scripts.flatMap(f=>hypotArity(f,fs.readFileSync(path.join(repo,f),'utf8')));
  const bad=inexactMath(raw);
  if(arity.length||bad.length)throw Error(bundle.name+': '+[...arity,...bad.map(b=>'not correctly rounded in the bundle: '+b)].join('; '));
  const dir=path.join(repo,'unity/IslandGame/Assets/Island/Resources');fs.mkdirSync(dir,{recursive:true});
  const output=path.join(dir,bundle.name+'.js.txt'),metadata=path.join(repo,'unity/IslandGame/BuildMetadata/'+bundle.name+'.manifest.json');fs.mkdirSync(path.dirname(metadata),{recursive:true});
  const manifest=JSON.stringify({protocol:'island-training-local-v1',sha256,bytes:Buffer.byteLength(raw),sourceFiles:Object.keys(metafile.inputs).sort()},null,2)+'\n';
  if(check){if(!fs.existsSync(output)||fs.readFileSync(output,'utf8')!==raw||!fs.existsSync(metadata)||fs.readFileSync(metadata,'utf8')!==manifest)throw Error('Stale '+bundle.name+' bundle');}
  else{fs.writeFileSync(output,raw);fs.writeFileSync(metadata,manifest);}
  results.push({bundle:bundle.name,sha256,bytes:Buffer.byteLength(raw)});
 }
 console.log(JSON.stringify({bundles:results,checked:check}));
})().catch(e=>{console.error(e);process.exitCode=1});
