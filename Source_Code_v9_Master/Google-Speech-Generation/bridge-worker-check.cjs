const fs=require('fs'),vm=require('vm'),assert=require('assert');
const path='R:/Google-AI Studio/RAVIX-Speech-Assistant/';let pendingJob=null,resultPosted=null,backup=null,sendCalls=[],createdListener=null;
const noop={addListener(){}};
const chrome={action:{onClicked:noop},runtime:{onInstalled:noop,onStartup:noop,onMessage:noop},alarms:{onAlarm:noop,create(){}},storage:{local:{async get(k){return k==='bridgeToken'?{bridgeToken:'test'}:{speechBackup:backup}},async set(x){if(x.speechBackup)backup=x.speechBackup},async remove(){backup=null}}},tabs:{async query(){return [{id:42}]},async sendMessage(id,m){sendCalls.push(m.type);if(m.type==='speech:has-output')return {ok:true,hasOutput:true,signature:'blob:current'};if(m.type==='speech:download'){setTimeout(()=>createdListener({id:9,url:'blob:https://aistudio.google.com/abc'}),5);return {ok:true}};return {ok:true}}},downloads:{onCreated:{addListener(f){createdListener=f},removeListener(){createdListener=null}},async search(){return [{id:9,state:'complete',fileSize:1024,filename:'test.wav'}]}}};
const fetch=async(url,opts)=>url.endsWith('/next')?{ok:true,json:async()=>({job:pendingJob})}:{ok:true,json:async()=>({ok:true})};
const context={chrome,fetch,AbortSignal,setTimeout,Date,console};vm.createContext(context);vm.runInContext(fs.readFileSync(path+'background.js','utf8'),context);
(async()=>{
 pendingJob={id:'1',action:'run_turn',payload:{}};let r=await vm.runInContext('pollBridge()',context);assert.equal(r.ok,false);assert.match(r.result.error,/downloaded and verified/);assert(!sendCalls.includes('speech:run-turn'));
 sendCalls=[];pendingJob={id:'2',action:'download',payload:{}};r=await vm.runInContext('pollBridge()',context);assert.equal(r.ok,true);assert.equal(backup.signature,'blob:current');assert.equal(backup.bytes,1024);
 sendCalls=[];pendingJob={id:'3',action:'run_turn',payload:{}};r=await vm.runInContext('pollBridge()',context);assert.equal(r.ok,true);assert(sendCalls.includes('speech:run-turn'));assert.equal(backup,null);
 console.log('PASS: existing output blocks Run; matching download unlocks exactly one Run (mocked Chrome APIs)');
})().catch(e=>{console.error(e);process.exitCode=1});
