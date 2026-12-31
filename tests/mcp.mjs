import {spawn,execFileSync} from 'node:child_process';
import {createInterface} from 'node:readline';
import {join} from 'node:path';
import {createHash,randomUUID} from 'node:crypto';
import {renameSync,copyFileSync,existsSync,mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
import {once} from 'node:events';
import {tmpdir} from 'node:os';
import assert from 'node:assert/strict';

// Windows can briefly deny replacing a status file during a concurrent read.
function publish(temp,path){
  for(let i=0;;i++){
    try{return renameSync(temp,path);}
    catch(error){
      if(i>=10 || !['EPERM','EBUSY','EACCES'].includes(error.code))throw error;
      Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0,10);
    }
  }
}
const source=process.env.EGO_TEST_BIN || join(import.meta.dirname,'..','bin');
const soak=process.argv[2]==='--soak';
const loop=process.argv[2]==='--guest-loop';
const endurance=process.argv[2]==='--endurance';
const offline=endurance || loop || soak || process.argv[2]==='--offline';
const bin=offline?mkdtempSync(join(tmpdir(),'ego-mcp-test-')):source;
if(offline){
  const files=existsSync(join(source,'EgoDesktop.Mcp.dll'))?readdirSync(source):['EgoDesktop.Mcp.exe'];
  for(const file of files){
    if(/^(EgoDesktop\.Mcp\.exe|.*\.dll|EgoDesktop\.Mcp\.(runtimeconfig|deps)\.json)$/i.test(file))
      copyFileSync(join(source,file),join(bin,file));
  }
}
function approveFixture(file='access.json'){
  assert(offline);
  execFileSync('pwsh.exe',['-NoProfile','-File',join(import.meta.dirname,'FixtureApproval.ps1'),bin,file],{windowsHide:true});
}
if(soak)writeFileSync(join(bin,'access.json'),JSON.stringify({Mode:'Observe',Images:'Off',Recording:false,MaskPasswords:true,KeepDays:0,Apps:[]}));
if(soak)approveFixture();
const server=spawn(join(bin,'EgoDesktop.Mcp.exe'),[],{windowsHide:true,stdio:['pipe','pipe',soak?'ignore':'inherit']});
const lines=createInterface({input:server.stdout})[Symbol.asyncIterator]();
let seq=0;
async function rpc(method,params,notify=false){
  const id=notify?undefined:++seq;
  server.stdin.write(JSON.stringify({jsonrpc:'2.0',id,method,params})+'\n');
  if(notify)return;
  for(;;){
    const {value,done}=await lines.next();
    assert(!done,'MCP server closed');
    const msg=JSON.parse(value);
    if(msg.id!==id)continue;
    if(msg.error || msg.result.isError) throw Error(msg.error?.message??msg.result.content[0].text.trim().split(/\r?\n/).slice(-2).join('\n'));
    return msg.result;
  }
}
const tool=(name,args={})=>rpc('tools/call',{name,arguments:args});
const timeout=setTimeout(()=>server.kill(),endurance?1500000:soak?300000:150000);
try {
  await rpc('initialize',{protocolVersion:'2025-11-25',capabilities:{},clientInfo:{name:'ego-smoke',version:'1'}});
  await rpc('notifications/initialized',{},true);
  const list=await rpc('tools/list',{});
  assert.match(list.tools.find(t=>t.name==='desktop_run').description,/50-second/);
  console.log(list.tools.map(t=>t.name));
  for (const name of ['session_status','session_start','session_resize','session_check','session_handoff','desktop_run',
    'scenario_save','scenario_list','scenario_run','scenario_matrix','run_details','compare_runs']) {
    assert(list.tools.some(t=>t.name===name),`Missing MCP tool: ${name}`);
  }
  if(endurance)await repeatScenario();
  else if (loop) await workerMatrix();
  else if (soak) await stress();
  else if (offline) await contracts();
  else if (process.argv[2]==='--fixture') await fixtureReplay();
  else if (process.argv[2] !== '--discovery-only') await interactive();
} finally {
  server.stdin.end();
  if(server.exitCode===null && server.signalCode===null)await once(server,'exit');
  clearTimeout(timeout);
  if(offline)approveFixture("cleanup");
  if(offline)rmSync(bin,{recursive:true,force:true,maxRetries:3});
}

// Requires an isolated test host alongside a running child-only EgoFixture.
async function fixtureReplay(){
  const json=async(name,args)=>JSON.parse((await tool(name,args)).content[0].text);
  const status=await json('session_status');
  assert.equal(status.control,'agent');
  assert.equal(status.access,'Restricted');
  assert(status.child>0 && status.parent!==status.child);
  const pid=Number(readFileSync(join(bin,'fixture.ready'),'utf8').split(',')[0]);
  assert(Number.isSafeInteger(pid) && pid>0);
  const selector={automationId:'editor',controlType:'Edit'};
  const steps=[
    {op:'attach',pid,path:join(bin,'EgoFixture.exe')},{op:'focus'},
    {op:'click',selector},{op:'press',key:'ControlKey+A'},
    {op:'type',text:'example'},{op:'assert_element',selector,state:'value',text:'example'}
  ];
  const saved=await json('scenario_save',{title:'Child focus test',steps});
  const view=await json('scenario_list',{id:saved.id});
  assert.deepEqual(view.requiredInputs.map(v=>v.step),[1,4,5,6]);
  const run=async value=>{
    const inputs=[{step:1,value:String(pid)},{step:4,value:'ControlKey+A'},{step:5,value},{step:6,value}];
    const result=await tool('scenario_run',{id:saved.id,inputs});
    const log=result.content[0].text;
    assert.match(log,/focus ok/);
    assert.match(log,/assert_element ok/);
    return log.match(/^runId=([a-f0-9-]+)/i)[1];
  };
  const baseline=await run('first run'),current=await run('second run');
  assert.notEqual(baseline,current);
  const diff=await json('compare_runs',{baseline,current});
  assert.equal(diff.current.outcome,'PASS');
  assert.equal(diff.baseline.outcome,'PASS');
  assert.equal(diff.firstOperationDifference,null);
  console.log('PASS child focus and scenario replay',status.parent,status.child,baseline,current);
}

async function stress(){
  console.log('SOAK_PID='+server.pid);
  const status=async()=>JSON.parse((await tool('session_status')).content[0].text);
  assert.equal((await status()).control,'offline');
  const steps=[{op:'attach',pid:123},{op:'snapshot'}];
  const saved=JSON.parse((await tool('scenario_save',{title:'QA',steps})).content[0].text);
  const start=performance.now();
  const times=[];
  for(let i=0;i<1200;i++){
    const t=performance.now();
    assert.equal((await status()).access,'Observe');
    const view=JSON.parse((await tool('scenario_list',{id:saved.id})).content[0].text);
    assert.equal(view.steps[0].pid,0);
    assert.equal(view.requiredInputs[0].field,'pid');
    times.push(performance.now()-t);
    await new Promise(resolve=>setTimeout(resolve,75));
  }
  times.sort((a,b)=>a-b);
  console.log(JSON.stringify({calls:times.length*2,elapsedMs:performance.now()-start,p95PairMs:times[Math.floor(times.length*.95)]}));
  console.log('PASS offline soak');
}

async function contracts(){
  const json=async(name,args)=>JSON.parse((await tool(name,args)).content[0].text);
  const defaults=await json('session_status');
  assert.equal(defaults.control,'offline');
  assert.equal(defaults.access,'Restricted');
  assert.equal(defaults.images,'Off');
  assert.equal(defaults.recording,false);
  await assert.rejects(tool('desktop_run',{steps:[{op:'launch',path:join(bin,'dummy.exe')}]}));
  // A guest path is independent of the runner's TEMP (which may use an 8.3 alias).
  const revision=randomUUID(),app='C:\\Ego Test\\dummy.exe';
  writeFileSync(join(bin,'environments.json'),JSON.stringify({Selected:1,Guests:[],Matrix:false,Revision:revision}));
  const request={steps:[{op:'launch',path:app}]};
  await assert.rejects(tool('desktop_run',request));
  const pending=JSON.parse(readFileSync(join(bin,'permission-request.json')));
  assert.equal(pending.Executable,app);
  const grant=join(bin,'permission-grant.json');
  writeFileSync(grant,JSON.stringify({...pending,Owner:process.pid,Once:true,Expires:pending.Expires+10000000}));
  // A document alone cannot grant access.
  await assert.rejects(tool('desktop_run',request));
  assert(existsSync(grant));
  approveFixture('permission-grant.json');
  writeFileSync(join(bin,'automation.pause'),'user');
  assert.equal((await json('session_status')).paused,true);
  await assert.rejects(tool('desktop_run',request));
  await assert.rejects(tool('session_start'));
  assert(existsSync(grant));
  rmSync(join(bin,'automation.pause'));
  await assert.rejects(tool('desktop_run',request)); // No connected guest.
  assert(existsSync(grant));
  await assert.rejects(tool('desktop_run',{steps:[...request.steps,{op:'capture'}]}));
  assert(existsSync(grant));
  await assert.rejects(tool('desktop_run',{steps:[...request.steps,{op:'wait',ms:30000},{op:'wait',ms:30000}]}),/50-second/);
  assert(existsSync(grant));
  const guest={Kind:1,Id:randomUUID(),Machine:'00000000-0000-0000-0000-000000000000',Label:'Sandbox'};
  const channel=join(bin,'guests',guest.Id.replaceAll('-',''));
  const status=join(channel,'out','status.json'),work=join(channel,'in','request.json');
  const heartbeat=Working=>writeFileSync(status,JSON.stringify({Id:guest.Id,Tick:621355968000000000+(Date.now()-100)*10000,
    Width:1280,Height:720,Paused:false,Working,Frame:0}));
  mkdirSync(join(channel,'out'),{recursive:true});
  writeFileSync(join(bin,'environments.json'),JSON.stringify({Selected:1,Guests:[guest],Matrix:false,Revision:revision}));
  const savedGrant=readFileSync(grant);
  heartbeat(true);
  await assert.rejects(tool('desktop_run',request)); // Busy
  assert(existsSync(grant));
  heartbeat(false);
  await assert.rejects(tool('desktop_run',request)); // Relay input directory missing
  assert(existsSync(grant));
  mkdirSync(join(channel,'in'));
  const relay=setInterval(()=>{
    if(!existsSync(work))return;
    clearInterval(relay);
    const {Run}=JSON.parse(readFileSync(work));
    writeFileSync(join(channel,'out',Run+'.json'),JSON.stringify({Run,Channel:guest.Id,Log:'fixture',Screens:[],Frames:[],
      Summary:{format:'ego-desktop/1',outcome:'PASS',failedStep:0,operations:['launch'],durationMs:10,frames:0}}));
  },25);
  try{await tool('desktop_run',request);}finally{clearInterval(relay);}
  assert(!existsSync(grant));
  writeFileSync(grant,savedGrant);
  await assert.rejects(tool('desktop_run',request));
  assert(!existsSync(work));
  rmSync(join(bin,'environments.json'));
  console.log('PASS restricted defaults, emergency lock and one-time approval');
  writeFileSync(join(bin,'access.json'),JSON.stringify({Mode:'Full',Images:'Desktop',KeepDays:0,Recording:true,MaskPasswords:false,Apps:[]}));
  await assert.rejects(tool('session_status'),/Access & privacy/); // Existing file without a matching dashboard record.
  approveFixture();
  assert.equal((await json('session_status')).access,'Full');
  const selector={automationId:'search',controlType:'Edit'};
  const steps=[
    {op:'launch',path:join(bin,'dummy.exe'),args:'argument-private'},
    {op:'set_value',selector,text:'text-private'},
    {op:'press',key:'ControlKey+S'},
    {op:'attach',pid:887712},
    {op:'assert_element',selector,state:'value',text:'expected-private'}
  ];
  const saved=await json('scenario_save',{title:'Local fixture',steps});
  const raw=readFileSync(join(bin,'scenarios',saved.id+'.json'),'utf8');
  assert.doesNotMatch(raw,/argument-private|text-private|ControlKey|887712|expected-private/);
  assert.equal((await json('scenario_list'))[0].id,saved.id);
  const preview=await json('scenario_list',{id:saved.id});
  assert.deepEqual(preview.requiredInputs.map(i=>i.field),['args','text','key','pid','text']);
  await assert.rejects(tool('scenario_run',{id:saved.id,inputs:[]}));
  await assert.rejects(tool('scenario_run',{id:saved.id,inputs:[{step:1,value:'a'},{step:1,value:'b'}]}));
  await assert.rejects(tool('scenario_save',{title:'internal',steps:[steps[0],{op:'start',path:steps[0].path}]}));
  await assert.rejects(tool('scenario_save',{title:'bad click',steps:[steps[0],{op:'click',x:1}]}));
  await environments(json,saved.id);
  const policy=join(bin,'access.json');
  writeFileSync(policy,JSON.stringify({Mode:'Observe',Images:'Off',KeepDays:0,Recording:false,MaskPasswords:true,Apps:[]}));
  await assert.rejects(tool('session_status'));
  approveFixture();
  assert.equal((await json('session_status')).access,'Observe');
  const original=readFileSync(policy);
  writeFileSync(policy,JSON.stringify({...JSON.parse(original),Mode:'Full'}));
  await assert.rejects(tool('session_status'));
  await assert.rejects(tool('scenario_save',{title:'unconfirmed',steps}));
  writeFileSync(policy,original);
  assert.equal((await json('session_status')).access,'Observe');
  await assert.rejects(tool('scenario_save',{title:'blocked',steps}));
  await assert.rejects(tool('scenario_run',{id:saved.id,inputs:['arg','txt','S','234','value'].map((value,i)=>({step:i+1,value}))}));
  await assert.rejects(tool('scenario_save',{title:'capture',steps:[steps[3],{op:'capture_window'}]}));
  writeFileSync(policy,'{}');
  await assert.rejects(tool('scenario_save',{title:'invalid policy',steps}));
  assert.equal(readdirSync(join(bin,'scenarios')).length,1);
  function mock(outcome,action,durationMs){
    const id=randomUUID(),folder=join(bin,id);
    mkdirSync(folder);
    writeFileSync(join(folder,'done'),'ok');
    writeFileSync(join(folder,'summary.json'),JSON.stringify({format:'ego-desktop/1',outcome,
      failedStep:outcome==='STOP'?2:0,operations:['launch',action],durationMs,frames:0}));
    return id;
  }
  const baseline=mock('PASS','wait',20),current=mock('STOP','assert_element',45);
  const result=await json('compare_runs',{baseline,current});
  assert.equal(result.firstOperationDifference,2);
  assert.equal(result.outcomeChanged,true);
  assert.equal(result.durationDeltaMs,25);
  if(process.argv[3]){
    // Copy only result metadata from the dedicated child test, never screenshots or input.
    const folder=process.argv[3];
    const ids=readdirSync(folder).filter(id=>/^[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}$/i.test(id));
    const runs=ids.map(id=>{
      mkdirSync(join(bin,id));
      for(const file of ['done','summary.json'])copyFileSync(join(folder,id,file),join(bin,id,file));
      return {id,summary:JSON.parse(readFileSync(join(bin,id,'summary.json'),'utf8'))};
    });
    const pass=runs.find(r=>r.summary.outcome==='PASS' && r.summary.operations[1]==='snapshot');
    assert(pass,'Expected a successful fixture snapshot');
    const stopped=runs.filter(r=>r.summary.outcome==='STOP');
    assert(stopped.length>0,'Expected a blocked fixture operation');
    for(const run of stopped){
      const diff=await json('compare_runs',{baseline:pass.id,current:run.id});
      assert.deepEqual(diff.baseline,pass.summary);
      assert.deepEqual(diff.current,run.summary);
      assert.equal(diff.outcomeChanged,true);
      assert.equal(diff.durationDeltaMs,run.summary.durationMs-pass.summary.durationMs);
    }
    console.log('PASS child report comparisons',stopped.length);
  }
  assert(!existsSync(join(bin,'host.pid')));
  console.log('PASS offline MCP contracts, policy checks, template redaction and comparison');
}

async function interactive(){
  const status=JSON.parse((await tool('session_start')).content[0].text);
  console.log(status);
  assert.equal(status.control,'agent');
  assert(status.child>0 && status.child!==status.parent);
  const modes=process.argv.slice(2);
  for (const mode of (modes.length ? modes : [status.resolution])) {
  const [width,height]=mode.split("x").map(Number);
  if(modes.length) {
    const state=JSON.parse((await tool("session_resize",{width,height})).content[0].text);
    assert.equal(state.resolution,mode);
  }
  assert.equal((await tool("session_check")).content[0].text,mode);
  const file=join(bin,'mcp-'+randomUUID()+'.rtf');
  writeFileSync(file,'{\\rtf1\\ansi }');
  const text='ego-desktop MCP smoke test';
  const result=await tool('desktop_run',{steps:[
    {op:'launch',path:join(process.env.ProgramFiles,'Windows NT','Accessories','wordpad.exe'),args:'"'+file+'"'},
    {op:'maximize'},{op:'wait',ms:600},{op:'snapshot'},
    {op:'click',x:Math.floor(width/2),y:260},{op:'record'},{op:'type',text},{op:'press',key:'ControlKey+S'},
    {op:'wait',ms:500},{op:'capture'},{op:'stop_record'},{op:'press',key:'Menu+F4'}
  ]});
  assert.match(result.content[0].text,/ControlType.Document/);
  assert(readFileSync(file,'latin1').includes(text));
  const report=result.content[0].text.split(/\r?\n/).find(line=>line.endsWith('report.html')).slice(13);
  assert.match(readFileSync(report,'utf8'),/[1-9]\d* frames/);
  const image=result.content.find(b=>b.type==='image');
  assert.equal(image.mimeType,'image/png');
  const png=Buffer.from(image.data,'base64');
  assert.equal(png.subarray(1,4).toString(),'PNG');
  assert.equal(png.readUInt32BE(16),width);assert.equal(png.readUInt32BE(20),height);
  console.log('PASS',mode,file,png.length,'bytes');
  }
}

async function environments(json,id){
  const links=[1,2].map(Kind=>({Kind,Id:randomUUID(),Machine:Kind===1?'00000000-0000-0000-0000-000000000000':randomUUID(),Label:Kind===1?'Sandbox':'VM'}));
  const folder=g=>join(bin,'guests',g.Id.replaceAll('-',''));
  const write=(file,data)=>{writeFileSync(file+'.tmp',JSON.stringify(data));publish(file+'.tmp',file)};
  const select=(Matrix,Selected=1)=>write(join(bin,'environments.json'),{Selected,Guests:links,Matrix});
  const targets=['Sandbox','HyperV'].map((backend,i)=>({backend,inputs:['args','test','Enter',String(100+i),'ok'].map((value,j)=>({step:j+1,value}))}));
  select(false);
  assert.equal((await json('session_status')).control,'offline');
  await assert.rejects(tool('session_start'));
  for(const g of links){
    for(const dir of ['in','out'])mkdirSync(join(folder(g),dir),{recursive:true});
    write(join(folder(g),'out','status.json'),{Id:g.Id,Tick:621355968000000000+(Date.now()-100)*10000,
      Width:1280,Height:720,Paused:false,Working:false,Frame:0});
  }
  assert.equal((await json('session_start')).backend,'Sandbox');
  await assert.rejects(tool('session_resize',{width:1024,height:768}));
  await assert.rejects(tool('scenario_matrix',{id,targets}));
  select(true);
  await assert.rejects(tool('scenario_matrix',{id,targets:[targets[0],targets[0]]}));
  await assert.rejects(tool('scenario_matrix',{id,targets:[targets[0],{backend:'HyperV'}]}));
  let revoke=false;
  const sent=new Set();
  const relay=setInterval(()=>{
    for(const g of links){
      const path=join(folder(g),'in','request.json');
      if(!existsSync(path))continue;
      const req=JSON.parse(readFileSync(path));
      if(sent.has(req.Run))continue;
      sent.add(req.Run);
      if(revoke){select(false);continue;}
      assert.equal(req.Channel,g.Id);
      assert.equal(req.Steps[3].pid,99+g.Kind);
      const statusPath=join(folder(g),'out','status.json');
      const idle=JSON.parse(readFileSync(statusPath));
      write(statusPath,{...idle,Working:true});
      setTimeout(()=>write(statusPath,idle),350);
      write(join(folder(g),'out',req.Run+'.json'),{Run:req.Run,Channel:g.Id,Log:'<script>guest</script>',
        Screens:[],Frames:[],Summary:{format:'ego-desktop/1',outcome:g.Kind===1?'PASS':'STOP',failedStep:g.Kind===1?0:5,
          operations:req.Steps.map(s=>s.op),durationMs:g.Kind*100,frames:0}});
    }
  },25);
  try{
    const {runs}=await json('scenario_matrix',{id,targets});
    assert.equal(sent.size,2);
    for(const g of links)assert.equal(JSON.parse(readFileSync(join(folder(g),'out','status.json'))).Working,false);
    assert.equal(runs[0].summary.backend,'Sandbox');
    assert.equal(runs[1].summary.backend,'HyperV');
    assert.equal(runs[1].difference.durationDeltaMs,100);
    assert.equal(runs[1].difference.outcomeChanged,true);
    assert.match(readFileSync(join(bin,runs[0].runId,'report.html'),'utf8'),/&lt;script&gt;/);
    const info=await json('run_details',{runId:runs[1].runId});
    assert.equal(info.failedOperation,'assert_element');
    const digest=createHash('sha256').update(readFileSync(join(bin,'scenarios',id+'.json'))).digest('hex').toUpperCase();
    const dashboard=async Digest=>{
      const proc=spawn(join(bin,'EgoDesktop.Mcp.exe'),['--replay'],{windowsHide:true,stdio:['pipe','pipe','inherit']});
      let response='';
      proc.stdout.on('data',data=>response+=data);
      proc.stdin.write(JSON.stringify({Id:id,Digest,Revision:links[0].Machine,Targets:targets})+'\n');
      const [code]=await once(proc,'exit');
      return {code,response};
    };
    assert.notEqual((await dashboard('wrong')).code,0);
    const replay=await dashboard(digest);
    assert.equal(replay.code,0);
    assert.equal(JSON.parse(replay.response).runs.length,2);
    assert.equal(sent.size,4);
    console.log('PASS reviewed desktop replay and rejected stale digest');
    revoke=true;
    await assert.rejects(tool('scenario_matrix',{id,targets}));
    assert.equal(sent.size,5);
    assert(!existsSync(join(folder(links[0]),'in','request.json')));
    assert(!existsSync(join(folder(links[1]),'in','request.json')));
    select(true);
    assert.equal((await json('session_handoff')).control,'user');
    await assert.rejects(tool('scenario_matrix',{id,targets}));
    await assert.rejects(tool('scenario_run',{id,inputs:targets[0].inputs}));
    assert.equal(sent.size,5);
    console.log('PASS approved matrix, in-flight revocation, preflight, per-target inputs, comparison, handoff');
  }finally{clearInterval(relay);rmSync(join(bin,'environments.json'));}
}

// Relay two real, isolated local workers. No VM access, images, application launches or input.
async function workerMatrix(){
  const json=async(name,args)=>JSON.parse((await tool(name,args)).content[0].text);
  const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
  const write=(file,data)=>{writeFileSync(file+'.tmp',data);publish(file+'.tmp',file)};
  const guests=[];
  const ticks=()=>621355968000000000+(Date.now()-100)*10000;
  writeFileSync(join(bin,'access.json'),JSON.stringify({Mode:'Observe',Images:'Off',KeepDays:0,Recording:false,MaskPasswords:true,Apps:[]}));
  approveFixture();
  function relay(g,stop=false){
    const {remote,local,link}=g;
    write(join(remote,'in','control.json'),JSON.stringify({Id:link.Id,Tick:ticks(),Pause:false,Stop:stop,Preview:false}));
    const path=join(local,'in','request.json'),dest=join(remote,'in','request.json');
    if(existsSync(path)){
      const raw=readFileSync(path),request=JSON.parse(raw);
      assert(['attach','measure'].includes(request.Steps[0].op) && request.Steps.length===1);
      if(g.run!==request.Run){write(dest,raw);g.run=request.Run;}
      const result=join(remote,'out',g.run+'.json');
      if(existsSync(result) && g.sent!==g.run){
        write(join(local,'out',g.run+'.json'),readFileSync(result));g.sent=g.run;
      }
    }else if(existsSync(dest))rmSync(dest);
    const status=join(remote,'out','status.json');
    if(!stop && existsSync(status))write(join(local,'out','status.json'),readFileSync(status));
  }
  let timer;
  try{
    for(const Kind of [1,2]){
      const Id=randomUUID(),key=Id.replaceAll('-','');
      const link={Kind,Id,Machine:Kind===1?'00000000-0000-0000-0000-000000000000':randomUUID(),Label:'Loop '+Kind};
      const remote=join(bin,'ego-'+key),local=join(bin,'guests',key);
      for(const root of [remote,local])for(const dir of ['in','out'])mkdirSync(join(root,dir),{recursive:true});
      const exe=join(remote,'GuestWorker.exe');
      copyFileSync(join(source,'GuestWorker.exe'),exe);
      guests.push({link,remote,local,proc:spawn(exe,['--vm-agent',Id],{windowsHide:true})});
    }
    timer=setInterval(()=>guests.forEach(g=>relay(g)),150);
    const select=Selected=>write(join(bin,'environments.json'),JSON.stringify({Selected,Guests:guests.map(g=>g.link),Matrix:true}));
    for(let i=0;i<100 && !guests.every(g=>existsSync(join(g.local,'out','status.json')));i++)await wait(150);
    for(const kind of [1,2]){
      select(kind);
      const status=await json('session_status');
      assert.equal(status.control,'agent');
      assert.equal((await tool('session_check')).content[0].text,status.resolution);
    }
    // Nonexistent PID gives a deterministic STOP at step one on each target.
    const {id}=await json('scenario_save',{title:'Missing process',steps:[{op:'attach',pid:2147483647}]});
    const targets=['Sandbox','HyperV'].map(backend=>({backend,inputs:[{step:1,value:'2147483647'}]}));
    const {runs}=await json('scenario_matrix',{id,targets});
    assert.deepEqual(runs.map(r=>r.summary.backend),['Sandbox','HyperV']);
    for(const {summary} of runs){
      assert.equal(summary.outcome,'STOP');
      assert.equal(summary.failedStep,1);
    }
    const diff=await json('compare_runs',{baseline:runs[0].runId,current:runs[1].runId});
    assert.equal(diff.outcomeChanged,false);
    console.log('PASS MCP to two local guest workers, measured screens, STOP comparison and stored summaries');
  }finally{
    clearInterval(timer);
    for(const g of guests){
      relay(g,true);
      if(g.proc.exitCode===null)await once(g.proc,'exit');
    }
  }
}

// Exercise the real stdio server, template binding, reports and route changes with a synthetic guest.
async function repeatScenario(){
  const json=async(name,args)=>JSON.parse((await tool(name,args)).content[0].text);
  const write=(file,data)=>{writeFileSync(file+'.tmp',JSON.stringify(data));publish(file+'.tmp',file)};
  const empty='00000000-0000-0000-0000-000000000000';
  const link={Kind:1,Id:randomUUID(),Machine:empty,Label:'Synthetic'};
  const base=join(bin,'guests',link.Id.replaceAll('-',''));
  for(const name of ['in','out'])mkdirSync(join(base,name),{recursive:true});
  write(join(bin,'access.json'),{Mode:'Observe',Images:'Off',Recording:false,MaskPasswords:true,KeepDays:0,Apps:[]});
  approveFixture();
  const settings=join(bin,'environments.json');
  const status=()=>write(join(base,'out','status.json'),{Id:link.Id,Tick:621355968000000000+(Date.now()-100)*10000,
    Width:1280,Height:720,Paused:false,Working:false,Frame:0});
  let last;
  const path=join(base,'in','request.json');
  const pulse=setInterval(status,1000);
  const reply=setInterval(()=>{
    if(!existsSync(path))return;
    const req=JSON.parse(readFileSync(path));
    if(req.Run===last)return;
    last=req.Run;
    assert.equal(req.Steps[0].op,'attach');
    write(join(base,'out',req.Run+'.json'),{Run:req.Run,Channel:link.Id,Log:'fixture',Screens:[],Frames:[],
      Summary:{format:'ego-desktop/1',outcome:'PASS',failedStep:0,operations:['attach','snapshot'],durationMs:5,frames:0}});
  },35);
  const started=performance.now();
  try{
    const {id}=await json('scenario_save',{title:'Synthetic',steps:[{op:'attach',pid:10},{op:'snapshot'}]});
    for(let i=0;i<1000;i++){
      if(i%10===0){
        write(settings,{Selected:1,Guests:[],Matrix:false,Revision:randomUUID()});
        assert.equal((await json('session_status')).control,'offline');
        status();write(settings,{Selected:1,Guests:[link],Matrix:false,Revision:randomUUID()});
        assert.equal((await json('session_status')).control,'agent');
      }
      const result=await tool('scenario_run',{id,inputs:[{step:1,value:'10'}]});
      assert.equal(result.content[0].text.split('\n')[0],'runId='+last);
      if((i+1)%100===0)console.log('Runs',i+1);
    }
    console.log('PASS 1000 synthetic scenario runs, 100 route cycles',Math.round(performance.now()-started),'ms');
  }finally{clearInterval(reply);clearInterval(pulse);}
}
