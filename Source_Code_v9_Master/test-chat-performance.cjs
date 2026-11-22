'use strict';
const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const html=fs.readFileSync(__dirname+'/agent-chat.html','utf8');const start=html.indexOf('    let feedFrame = 0, feedForceBottom = false;');const end=html.indexOf('    // Process event lines',start);assert.ok(start>=0&&end>start);
function setup(top,height=1000) {let callback,builds=0;const container={scrollTop:top,scrollHeight:height,clientHeight:200};const mount={replaceChildren(){builds++;container.scrollHeight=1500}};const context={document:{createDocumentFragment:()=>({append(){}})},$:(id)=>id==='messages'?container:mount,messages:[],active:false,ensureSystemCard(){},requestAnimationFrame:fn=>(callback=fn,1)};vm.createContext(context);vm.runInContext(html.slice(start,end),context);return {context,container,paint:()=>callback(),builds:()=>builds};}
test('history at bottom follows the latest message',()=>{const x=setup(800);x.context.renderFeed();x.paint();assert.equal(x.container.scrollTop,1500)});
test('scrolling up remains at the same location',()=>{const x=setup(100);x.context.renderFeed();x.paint();assert.equal(x.container.scrollTop,100)});
test('a burst of events batches into one render',()=>{const x=setup(800);for(let i=0;i<100;i++)x.context.renderFeed();x.paint();assert.equal(x.builds(),1)});
