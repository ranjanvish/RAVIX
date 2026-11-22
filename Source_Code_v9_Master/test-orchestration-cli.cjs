'use strict';
const {test}=require('node:test');
const assert=require('node:assert/strict');
const {execute}=require('./ravix-orchestration-cli.cjs');
test('doctor reports hub health and does not infer Antigravity authentication',async()=>{
  const result=await execute(['doctor','--json'],async url=>url==='/status'?{ready:true,hubVersion:'1',extensionConnected:true}:{providers:[{id:'antigravity',status:'signed_in',live:true}]});
  assert.equal(result.ok,true);assert.equal(result.providers[0].status,'unverified');assert.equal(result.providers[0].live,false);
});
test('doctor fails closed when hub is unavailable',async()=>{
  const result=await execute(['doctor'],async url=>{if(url==='/status')throw Error('offline');return {providers:[]}});
  assert.equal(result.ok,false);assert.equal(result.errors[0].code,'PROVIDER_UNAVAILABLE');
});
test('tools inspect uses the shared registry and rejects unknown names',async()=>{
  const list=async()=>[{name:'flow_status',inputSchema:{type:'object'}}];
  assert.equal((await execute(['tools','inspect','flow_status'],null,list)).tool.name,'flow_status');
  await assert.rejects(()=>execute(['tools','inspect','missing'],null,list),{code:'TOOL_NOT_FOUND'});
});
test('job status rejects malformed IDs before making any request',async()=>{
  await assert.rejects(()=>execute(['job','status','../x'],()=>{throw Error('unexpected request')}),{code:'INVALID_INPUT'});
});
