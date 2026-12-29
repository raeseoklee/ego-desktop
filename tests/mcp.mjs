import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {join} from 'node:path';
import {randomUUID} from 'node:crypto';
import {copyFileSync,existsSync,mkdirSync,mkdtempSync,readFileSync,readdirSync,rmSync,writeFileSync} from 'node:fs';
import {once} from 'node:events';
import {tmpdir} from 'node:os';
import assert from 'node:assert/strict';

const source=process.env.EGO_TEST_BIN || join(import.meta.dirname,'..','bin');
const offline=process.argv[2]==='--offline';
const bin=offline?mkdtempSync(join(tmpdir(),'ego-mcp-test-')):source;
if(offline){
  const files=existsSync(join(source,'EgoDesktop.Mcp.dll'))?readdirSync(source):['EgoDesktop.Mcp.exe'];
  for(const file of files){
    if(/^(EgoDesktop\.Mcp\.exe|.*\.dll|EgoDesktop\.Mcp\.(runtimeconfig|deps)\.json)$/i.test(file))
      copyFileSync(join(source,file),join(bin,file));
  }
}
const server=spawn(join(bin,'EgoDesktop.Mcp.exe'),[],{windowsHide:true,stdio:['pipe','pipe','inherit']});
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
const timeout=setTimeout(()=>server.kill(),150000);
try {
  await rpc('initialize',{protocolVersion:'2025-11-25',capabilities:{},clientInfo:{name:'ego-smoke',version:'1'}});
  await rpc('notifications/initialized',{},true);
  const list=await rpc('tools/list',{});
  console.log(list.tools.map(t=>t.name));
  for (const name of ['session_status','session_start','session_resize','session_check','session_handoff','desktop_run',
    'scenario_save','scenario_list','scenario_run','compare_runs']) {
    assert(list.tools.some(t=>t.name===name),`Missing MCP tool: ${name}`);
  }
  if (offline) await contracts();
  else if (process.argv[2] !== '--discovery-only') await interactive();
} finally {
  server.stdin.end();
  if(server.exitCode===null && server.signalCode===null)await once(server,'exit');
  clearTimeout(timeout);
  if(offline)rmSync(bin,{recursive:true,force:true,maxRetries:3});
}

async function contracts(){
  const json=async(name,args)=>JSON.parse((await tool(name,args)).content[0].text);
  assert.equal((await json('session_status')).control,'offline');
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
  const policy=join(bin,'access.json');
  writeFileSync(policy,JSON.stringify({Mode:'Observe',Images:'Off',KeepDays:0,Recording:false,MaskPasswords:true,Apps:[]}));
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
