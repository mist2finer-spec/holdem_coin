const fs=require('fs'),path=require('path'),crypto=require('crypto');
const repo=path.resolve(__dirname,'..'),requireMini=require('module').createRequire(path.join(repo,'mini-services/poker-server/package.json'));
// Two Unity kernel bundles since the 2026-12-07 cleanup 4 (same esbuild options, same protocol and globals):
// TrainingCombatKernel = the tutorial stage on the mount engine (+ the mount/boss boots the tests use), ChapterCombatKernel = the chapter run.
const BUNDLES=[
 {entry:'src/lib/training-client-kernel.ts',name:'TrainingCombatKernel'},
 {entry:'src/lib/chapter-client-kernel.ts',name:'ChapterCombatKernel'},
];
(async()=>{
 const check=process.argv.includes('--check'),results=[];
 for(const bundle of BUNDLES){
  const {outputFiles,metafile}=await requireMini('esbuild').build({entryPoints:[path.join(repo,bundle.entry)],bundle:true,write:false,platform:'browser',format:'iife',target:'es2020',minify:true,metafile:true});
  const raw=outputFiles[0].text,sha256=crypto.createHash('sha256').update(raw).digest('hex');
  const dir=path.join(repo,'unity/IslandGame/Assets/Island/Resources');fs.mkdirSync(dir,{recursive:true});
  const output=path.join(dir,bundle.name+'.js.txt'),metadata=path.join(repo,'unity/IslandGame/BuildMetadata/'+bundle.name+'.manifest.json');fs.mkdirSync(path.dirname(metadata),{recursive:true});
  const manifest=JSON.stringify({protocol:'island-training-local-v1',sha256,bytes:Buffer.byteLength(raw),sourceFiles:Object.keys(metafile.inputs).sort()},null,2)+'\n';
  if(check){if(!fs.existsSync(output)||fs.readFileSync(output,'utf8')!==raw||!fs.existsSync(metadata)||fs.readFileSync(metadata,'utf8')!==manifest)throw Error('Stale '+bundle.name+' bundle');}
  else{fs.writeFileSync(output,raw);fs.writeFileSync(metadata,manifest);}
  results.push({bundle:bundle.name,sha256,bytes:Buffer.byteLength(raw)});
 }
 console.log(JSON.stringify({bundles:results,checked:check}));
})().catch(e=>{console.error(e);process.exitCode=1});
