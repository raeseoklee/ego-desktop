// Probe real CLI clients without an external model, desktop input or the user's profile.
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import {join} from 'node:path';
import {createServer} from 'node:http';
import {once} from 'node:events';
import {copyFileSync,writeFileSync,mkdtempSync,existsSync,mkdirSync,rmSync} from 'node:fs';
import {setTimeout as wait} from 'node:timers/promises';
import assert from 'node:assert/strict';

const client=process.argv[2];
assert(['codex','claude'].includes(client),'Specify codex or claude');
const artifacts=join(import.meta.dirname,'../artifacts');
mkdirSync(artifacts,{recursive:true});
const root=mkdtempSync(join(artifacts,'ego client '));
const expected=['session_status','session_start','session_resize','session_check','session_handoff',
  'desktop_run','scenario_save','scenario_list','scenario_run','scenario_matrix','run_details','compare_runs'].sort();
const command=join(root,'EgoDesktop.Mcp.exe');
copyFileSync(join(process.env.EGO_TEST_BIN, 'EgoDesktop.Mcp.exe'),command);
const env=Object.fromEntries(Object.entries(process.env).filter(([key])=>
  /^(path|pathext|systemroot|windir|comspec|temp|tmp|programfiles|programdata|processor_architecture|number_of_processors)$/i.test(key)));
Object.assign(env,{HOME:root,USERPROFILE:root,APPDATA:root,LOCALAPPDATA:root,CODEX_HOME:root,
  CLAUDE_CONFIG_DIR:root,CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC:'1'});
const name='ego-desktop';
const npm=join(process.env.APPDATA,'npm/node_modules/@openai/codex/bin/codex.js');
const useNode=client==='codex' && existsSync(npm);
const exe=useNode?process.execPath:client+'.exe';
// A loopback-only fixture supplies a deterministic request for the read-only status tool.
// No account, external provider, user prompt or client-wide permission change is required.
const tool='mcp__ego-desktop__session_status';
let requested=false,verified=false;
const fixture=createServer(async(req,res)=>{
  if(client!=='claude' || !req.url.startsWith('/v1/messages') || req.url.includes('count_tokens')){
    res.writeHead(404).end();
    return;
  }
  let raw='';
  for await(const chunk of req)raw+=chunk;
  const data=JSON.parse(raw);
  const reply=data.messages?.flatMap(m=>Array.isArray(m.content)?m.content:[])
    .find(c=>c.type==='tool_result' && c.tool_use_id==='toolu_egotest');
  if(reply){
    const text=typeof reply.content==='string'?reply.content:reply.content.find(c=>c.type==='text')?.text;
    try{
      const status=JSON.parse(text);
      verified=!reply.is_error && status.control==='offline' && status.access==='Restricted';
    }catch{}
  }
  const call=!requested && data.tools?.some(t=>t.name===tool);
  if(call)requested=true;
  const message={id:'msg_egotest',type:'message',role:'assistant',model:data.model,
    content:[],stop_reason:null,stop_sequence:null,usage:{input_tokens:1,output_tokens:0}};
  const block=call?{type:'tool_use',id:'toolu_egotest',name:tool,input:{}}:{type:'text',text:''};
  const delta=call?{type:'input_json_delta',partial_json:'{}'}:{type:'text_delta',text:'Done'};
  const stop_reason=call?'tool_use':'end_turn';
  if(!data.stream){
    res.writeHead(200,{'Content-Type':'application/json'}).end(JSON.stringify({...message,content:[call?block:{type:'text',text:'Done'}],stop_reason}));
    return;
  }
  res.writeHead(200,{'Content-Type':'text/event-stream'});
  function emit(type,body){res.write('event: '+type+'\ndata: '+JSON.stringify({type,...body})+'\n\n');}
  emit('message_start',{message});
  emit('content_block_start',{index:0,content_block:block});
  emit('content_block_delta',{index:0,delta});
  emit('content_block_stop',{index:0});
  emit('message_delta',{delta:{stop_reason,stop_sequence:null},usage:{output_tokens:1}});
  emit('message_stop',{});
  res.end();
});
fixture.listen(0,'127.0.0.1');
await once(fixture,'listening');
fixture.unref();
const origin='http://127.0.0.1:'+fixture.address().port;
if(client==='claude')Object.assign(env,{ANTHROPIC_BASE_URL:origin,ANTHROPIC_API_KEY:'local-test-only'});
const args=client==='codex'?[...(useNode?[npm]:[]),'app-server']:
  ['--bare','--print','--tools','','--allowedTools',tool,'--max-turns','3','--no-session-persistence','--verbose','--input-format','stream-json',
    '--output-format','stream-json','--strict-mcp-config','--mcp-config',join(root,'client.json')];
if(client==='codex')writeFileSync(join(root,'config.toml'),
  'model_provider = "fixture"\n[model_providers.fixture]\nname = "fixture"\nbase_url = "'+origin+'/v1"\nwire_api = "responses"\n[analytics]\nenabled = false\n[mcp_servers.ego-desktop]\ncommand = '+JSON.stringify(command)+'\n');
else writeFileSync(join(root,'client.json'),JSON.stringify({mcpServers:{[name]:{command,args:[]}}}));
const proc=spawn(exe,args,{env,cwd:root,windowsHide:true,stdio:['pipe','pipe','inherit']});
const lines=createInterface({input:proc.stdout})[Symbol.asyncIterator]();
const send=msg=>proc.stdin.write(JSON.stringify(msg)+'\n');
let seq=0;
async function request(method,params={}){
  const id=++seq;
  send(client==='codex'?{id,method,params}:{type:'control_request',request_id:String(id),request:{subtype:method,...params}});
  while(true){
    const {value,done}=await lines.next();
    if(done)throw Error('Client closed during '+method);
    const msg=JSON.parse(value);
    if(client==='codex' && msg.id===id){
      if(msg.error)throw Error(msg.error.message);
      return msg.result;
    }
    if(client==='claude' && msg.type==='control_response' && msg.response.request_id===String(id)){
      if(msg.response.subtype!=='success')throw Error(msg.response.error);
      return msg.response.response;
    }
  }
}
const timeout=setTimeout(()=>proc.kill(),45000);
try{
  if(client==='codex'){
    await request('initialize',{clientInfo:{name:'ego_test',version:'1.0'},capabilities:{experimentalApi:true}});
    send({method:'initialized'});
    const {thread}=await request('thread/start',{cwd:root,ephemeral:true,approvalPolicy:'never',sandbox:'read-only'});
    const threadId=thread.id;
    const result=await request('mcpServerStatus/list',{threadId,serverName:name});
    const tools=result.data.find(x=>x.name===name)?.tools;
    assert.deepEqual(Object.keys(tools??{}).sort(),expected);
    const reply=await request('mcpServer/tool/call',{threadId,server:name,tool:'session_status',arguments:{}});
    assert(!reply.isError);
    const status=JSON.parse(reply.content[0].text);
    assert.equal(status.access,'Restricted');
    assert.equal(status.control,'offline');
    console.log('PASS Codex discovered 12 tools and called session_status');
  }else{
    await request('initialize');
    for(let i=0;i<30;i++){
      const result=await request('mcp_status');
      const server=result.mcpServers.find(s=>s.name===name);
      if(server?.status==='connected'){
        assert.deepEqual(server.tools.map(t=>t.name).sort(),expected);
        console.log('PASS Claude Code connected and discovered 12 tools');
        break;
      }
      if(i===29)throw Error('Claude MCP status '+server?.status);
      await wait(400);
    }
    send({type:'user',message:{role:'user',content:'Check local test status.'}});
    while(true){
      const {value,done}=await lines.next();
      if(done)throw Error('Claude closed before result');
      const item=JSON.parse(value);
      if(item.type==='result'){
        assert(requested,'Fixture did not receive the MCP tool definition');
        assert(verified,'Fixture did not receive the restricted, offline result');
        assert(!item.is_error);
        console.log('PASS Claude Code called session_status using a local model fixture');
        break;
      }
    }
  }
}finally{
  fixture.close();
  fixture.closeAllConnections();
  proc.stdin.end();
  clearTimeout(timeout);
  const killer=setTimeout(()=>proc.kill(),4000);
  if(proc.exitCode===null && !proc.signalCode)await once(proc,'close');
  clearTimeout(killer);
  // Only remove the unique, disposable profile created by this invocation.
  if(root.startsWith(join(artifacts,'ego client ')))rmSync(root,{recursive:true,maxRetries:8,retryDelay:200});
}
