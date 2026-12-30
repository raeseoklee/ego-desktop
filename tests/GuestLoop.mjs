// Run the packaged worker on a private file channel. No capture, app launch or input.
import {spawn} from 'node:child_process';
import {randomUUID} from 'node:crypto';
import {copyFileSync,existsSync,mkdirSync,readFileSync,renameSync,rmSync,writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {setTimeout as delay} from 'node:timers/promises';
import assert from 'node:assert/strict';
const id=randomUUID(), root=join(tmpdir(),'ego-'+id.replaceAll('-',''));
const exe=join(root,'GuestWorker.exe');
mkdirSync(root);
for(const name of ['in','out'])mkdirSync(join(root,name));
copyFileSync(join(process.env.EGO_TEST_BIN,'GuestWorker.exe'),exe);
const worker=spawn(exe,['--vm-agent',id],{windowsHide:true});
const input=name=>join(root,'in',name+'.json');
const read=name=>{const path=join(root,'out',name+'.json');return existsSync(path)?JSON.parse(readFileSync(path)):null};
function send(name,data){
  const path=input(name);
  writeFileSync(path+'.tmp',JSON.stringify(data));renameSync(path+'.tmp',path);
}
const tick=()=>621355968000000000+(Date.now()-100)*10000;
let pause=false;
const pulse=Stop=>send('control',{Id:id,Tick:tick(),Pause:pause,Stop,Preview:false});
const timer=setInterval(()=>pulse(false),400);
async function until(test){
  for(let i=0;i<120;i++){
    if(test())return;
    assert.equal(worker.exitCode,null,'unexpected worker exit');
    await delay(100);
  }
  throw Error('Timed out waiting for '+test);
}
function request(){
  const Run=randomUUID();
  send('request',{Run,Channel:id,Deadline:tick()+200000000,Steps:[{op:'measure'}],
    Policy:{Mode:2,Images:0,Recording:false,MaskPasswords:true,KeepDays:0,Apps:[]}});
  return Run;
}
try{
  await until(()=>read('status')?.Id===id);
  let run=request();
  await until(()=>read(run));
  assert.equal(read(run).Summary.outcome,'PASS',read(run).Log);
  assert.match(read(run).Log,/pixels=\d+x\d+;/);
  assert.equal(read(run).Screens.length,0);
  rmSync(input('request'));
  pause=true;
  await until(()=>read('status')?.Paused);
  run=request();
  await delay(1100);
  assert(!read(run) && !read('status').Working);
  rmSync(input('request'));
  pause=false;
  await until(()=>read('status')?.Paused===false);
  run=request();
  await until(()=>read(run));
  assert.equal(read(run).Summary.outcome,'PASS');
  assert(!existsSync(join(root,'out','frame.jpg')));
  console.log('PASS packaged guest worker measurement, pause, resume and disabled preview');
}finally{
  clearInterval(timer);pulse(true);
  await until(()=>worker.exitCode!==null);
  rmSync(root,{recursive:true,maxRetries:4});
}
