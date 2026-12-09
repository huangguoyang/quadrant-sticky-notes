const {_electron:electron}=require('playwright');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const root=path.resolve(__dirname,'..');
const dataDir=path.join(root,'tests','run-'+Date.now());
const wait=ms=>new Promise(r=>setTimeout(r,ms));
let app,main,checks=0;
const contentOnly=process.argv.includes('--content-only');
if(contentOnly)console.log('LIMITATION: native always-on-top assertions excluded; this Windows host currently returns false even for a direct setAlwaysOnTop(true) call.');
async function check(name,fn){try{await fn();checks++;console.log('PASS '+name);}catch(error){if(app)console.log('DIAGNOSTIC',await app.evaluate(({BrowserWindow})=>({windows:BrowserWindow.getAllWindows().map(w=>({url:w.webContents.getURL(),top:w.isAlwaysOnTop(),visible:w.isVisible()})),events:global.__topEvents})));throw error;}}
async function launch(){app=await electron.launch({executablePath:path.join(root,'tools','electron-win','electron.exe'),args:[path.join(root,'app')],env:{...process.env,QUADRANT_TEST_DATA:dataDir}});await app.firstWindow();for(let i=0;i<40;i++){main=app.windows().find(p=>p.url().endsWith('index.html'));if(main)break;await wait(100);}await main.waitForSelector('.quadrant');for(let i=0;i<60;i++){if(await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().some(w=>w.isVisible()&&w.webContents.getURL().endsWith('index.html'))))break;await wait(100);}}
async function saved(){await main.waitForFunction(()=>document.querySelector('#status').textContent==='已保存到本机');}
(async()=>{
 await launch();
 await app.evaluate(({BrowserWindow})=>{global.__topEvents=[];for(const win of BrowserWindow.getAllWindows()){global.__topEvents.push({id:win.id,event:'initial',top:win.isAlwaysOnTop()});win.on('always-on-top-changed',(_,top)=>global.__topEvents.push({id:win.id,event:'change',top}));win.on('resize',()=>global.__topEvents.push({id:win.id,event:'resize',top:win.isAlwaysOnTop()}));}});
 const errors=[];main.on('pageerror',e=>errors.push(e.message));
 await check('固定标题和说明不可编辑，8 项默认事项',async()=>{assert.equal(await main.locator('.qhead input,.qhead textarea,[contenteditable=true]').count(),0);assert.equal(await main.locator('.item').count(),8);assert.equal(await main.locator('h2').allTextContents().then(a=>a.join('|')),'重要且紧急|重要不紧急|紧急不重要|不重要不紧急');});
 await check('中文编辑、新增与草稿自动保存',async()=>{await main.locator('.q0 .task-text').first().fill('跨平台测试：中文 ✅');await saved();await main.locator('.q2 .new-task textarea').fill('待办：明天寄出资料');await saved();await main.locator('.q2 .new-task textarea').press('Enter');await main.waitForFunction(()=>document.querySelectorAll('.q2 .item').length===3);await main.locator('.q3 .new-task textarea').fill('未提交的草稿');await saved();assert.equal(JSON.parse(fs.readFileSync(path.join(dataDir,'notes.json'),'utf8')).Quadrants[3].Draft,'未提交的草稿');});
 await check('四象限打勾后进入统一归档',async()=>{for(let i=0;i<4;i++){await main.locator('.q'+i+' .check').first().click();await main.waitForFunction(n=>Number(document.querySelector('#archiveCount').textContent)===n,i+1);}await main.locator('#archiveTab').click();assert.equal(await main.locator('.archive-row').count(),4);assert.match(await main.locator('#archiveList').innerText(),/跨平台测试：中文 ✅/);await main.screenshot({path:path.join(root,'tests','Mac版-归档预览.png')});});
 await check('按象限筛选归档、恢复、删除归档及撤销',async()=>{await main.locator('#filter').selectOption('0');assert.equal(await main.locator('.archive-row').count(),1);await main.locator('.restore').click();await main.waitForFunction(()=>document.querySelector('#archiveCount').textContent==='3');await main.locator('#undo').click();await main.waitForFunction(()=>document.querySelector('#archiveCount').textContent==='4');await main.locator('.archive-row .delete').click();await main.waitForFunction(()=>document.querySelector('#archiveCount').textContent==='3');await main.locator('#undo').click();await main.waitForFunction(()=>document.querySelector('#archiveCount').textContent==='4');await main.locator('#filter').selectOption('all');});
 await check('删除待办和撤销不会丢失事项',async()=>{await main.locator('#tasksTab').click();const before=await main.locator('.item').count();await main.locator('.q1 .delete').first().click();await main.waitForFunction(n=>document.querySelectorAll('.item').length===n,before-1);await main.locator('#undo').click();await main.waitForFunction(n=>document.querySelectorAll('.item').length===n,before);await main.screenshot({path:path.join(root,'tests','Mac版-四象限预览.png')});});
 await check(contentOnly?'固定置顶状态与保存（不含原生层级验证）':'固定置顶且无法通过旧开关关闭',async()=>{assert.equal(await main.locator('#pin').evaluate(e=>e.tagName),'SPAN');await main.evaluate(()=>window.notes.window('pin'));await main.waitForFunction(()=>document.querySelector('#pin').textContent==='● 始终置顶');assert.equal((await main.evaluate(()=>window.notes.get())).state.Pinned,true);if(!contentOnly)assert.equal(await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).isAlwaysOnTop()),true);});
 await check('输入焦点和原生降层后恢复置顶，且不抢其他窗口焦点',async()=>{
   await app.evaluate(({app,BrowserWindow})=>{
     const req=process.getBuiltinModule('module').createRequire(app.getAppPath()+'/main.cjs');
     global.__nativeLayerForTest=req('./desktop-layer.cjs').createNativeBridge();
     const ffi=req('koffi'),u=ffi.load('user32.dll');
     global.__setPositionForTest=u.func('int __stdcall SetWindowPos(void *hwnd,void *after,int x,int y,int cx,int cy,uint32_t flags)');
     global.__foregroundForTest=u.func('void * __stdcall GetForegroundWindow(void)');
     const w=BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html'));
     global.__setPositionForTest(w.getNativeWindowHandle().readBigUInt64LE(),-2n,0,0,0,0,1|2|16);
   });
   const input=main.locator('.q0 .new-task textarea');await input.focus();await input.pressSequentially('focus layer test');await saved();
   await wait(1100);
   assert.equal(await app.evaluate(({BrowserWindow})=>global.__nativeLayerForTest.read(BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html'))).topmost),true);
   assert.equal(await input.evaluate(e=>document.activeElement===e),true);
   await app.evaluate(({BrowserWindow})=>{global.__focusCompetitor=new BrowserWindow({width:160,height:100,show:true});global.__focusCompetitor.focus();});
   await wait(1200);
   assert.equal(await app.evaluate(()=>global.__foregroundForTest()===global.__focusCompetitor.getNativeWindowHandle().readBigUInt64LE()),true);
   assert.equal(await app.evaluate(({BrowserWindow})=>global.__nativeLayerForTest.read(BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html'))).topmost),true);
   await app.evaluate(()=>{global.__focusCompetitor.destroy();delete global.__focusCompetitor;});
   await input.fill('');await saved();
 });
 await check('最小窗口尺寸仍显示新增、归档、底栏',async()=>{await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).setSize(560,460));await wait(300);const bottom=await main.locator('footer').boundingBox();const viewport=await main.evaluate(()=>innerHeight);assert.ok(bottom.y+bottom.height<=viewport+1);assert.equal(await main.locator('.new-task').count(),4);await main.screenshot({path:path.join(root,'tests','Mac版-最小尺寸.png')});await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).setSize(740,610));});
 await check('双击标题收起，双击悬浮球展开',async()=>{await main.locator('.brand strong').dblclick();await wait(400);const state=await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().map(w=>({url:w.webContents.getURL(),visible:w.isVisible(),top:w.isAlwaysOnTop(),bounds:w.getBounds()})));assert.equal(state.find(w=>w.url.endsWith('index.html')).visible,false);const b=state.find(w=>w.url.endsWith('bubble.html'));assert.equal(b.visible,true);if(!contentOnly)assert.equal(b.top,true);assert.equal(b.bounds.width,72);const ball=app.windows().find(p=>p.url().endsWith('bubble.html'));await ball.screenshot({path:path.join(root,'tests','Mac版-悬浮球.png')});await ball.locator('#ball').dblclick();await wait(400);assert.equal(await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).isVisible()),true);});
 await check('关闭 X 和系统关闭均收成悬浮球',async()=>{
   await main.locator('#close').click();await wait(250);
   assert.equal(await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('bubble.html')).isVisible()),true);
   await app.windows().find(p=>p.url().endsWith('bubble.html')).locator('#ball').dblclick();await wait(250);
   await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).close());await wait(250);
   assert.equal(app.windows().length,2);assert.equal(await app.evaluate(({BrowserWindow})=>BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('index.html')).isVisible()),false);
   await app.windows().find(p=>p.url().endsWith('bubble.html')).locator('#ball').dblclick();await wait(250);
 });
 await check('退出并重新打开恢复归档、草稿与固定置顶',async()=>{await app.close();await launch();assert.equal(await main.locator('#archiveCount').textContent(),'4');assert.equal(await main.locator('.q3 .new-task textarea').inputValue(),'未提交的草稿');assert.match(await main.locator('#pin').textContent(),/始终置顶/);});
 assert.deepEqual(errors,[]);console.log(`SUCCESS: ${checks} integration scenarios; data=${dataDir}`);
 await check('底部输入框实际复制、粘贴多行及剪切',async()=>{
   await app.evaluate(async({clipboard,ClipboardItem})=>{const items=await clipboard.read();global.__clipForTest=await Promise.all(items.map(async item=>new ClipboardItem(Object.fromEntries(await Promise.all(item.types.map(async type=>[type,await item.getType(type)]))))));await clipboard.writeText('粘贴第一条 ✅\n粘贴第二条');});
   try{
     const input=main.locator('.q0 .new-task textarea');await input.focus();await input.press('Control+V');await saved();
     assert.equal(await input.inputValue(),'粘贴第一条 ✅\n粘贴第二条');
     await input.press('Control+A');await input.press('Control+C');assert.equal((await app.evaluate(({clipboard})=>clipboard.readText())).replace(/\r\n/g,'\n'),'粘贴第一条 ✅\n粘贴第二条');
     await input.press('Control+X');await saved();assert.equal(await input.inputValue(),'');
     await input.press('Control+V');await saved();const before=await main.locator('.q0 .item').count();await input.press('Enter');
     await main.waitForFunction(n=>document.querySelectorAll('.q0 .item').length===n,before+2);
   }finally{await app.evaluate(async({clipboard})=>{await clipboard.write(global.__clipForTest);delete global.__clipForTest;});}
 });
 await check('悬浮球右键菜单的退出软件确实结束应用',async()=>{
   await main.locator('#close').click();await wait(250);
   const menuLabels=await app.evaluate(({BrowserWindow,Menu})=>{
     const ball=BrowserWindow.getAllWindows().find(w=>w.webContents.getURL().endsWith('bubble.html'));
     const original=Menu.prototype.popup;
     Menu.prototype.popup=function(){global.__bubbleMenuForTest=this;};
     try{ball.webContents.emit('context-menu',{},{});}finally{Menu.prototype.popup=original;}
     return global.__bubbleMenuForTest.items.map(item=>item.label);
   });
   assert.ok(menuLabels.includes('退出软件'));
   const closed=app.waitForEvent('close');
   await app.evaluate(()=>{setTimeout(()=>global.__bubbleMenuForTest.items.find(item=>item.label==='退出软件').click(),20);});
   await closed;app=null;
   const savedState=JSON.parse(fs.readFileSync(path.join(dataDir,'notes.json'),'utf8'));assert.equal(savedState.IsBubble,true);assert.equal(savedState.Pinned,true);
 });
 console.log(`FINAL SUCCESS: ${checks} integration scenarios`);
})().catch(async e=>{console.error(e);if(app)await app.close().catch(()=>{});process.exitCode=1;});
