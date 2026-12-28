import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {join} from 'node:path';
import {randomUUID} from 'node:crypto';
import {readFileSync,writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';

const bin=process.env.EGO_TEST_BIN || join(import.meta.dirname,'..','bin');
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
  for (const name of ['session_status','session_start','session_resize','session_check','session_handoff','desktop_run']) {
    assert(list.tools.some(t=>t.name===name),`Missing MCP tool: ${name}`);
  }
  if (process.argv[2] !== '--discovery-only') await interactive();
} finally { clearTimeout(timeout);server.stdin.end(); }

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
