const {app,BrowserWindow,ipcMain,Menu,screen,dialog,shell}=require('electron');
const fs=require('node:fs');
const path=require('node:path');
const {Store}=require('./store.cjs');
const {labels,normalize,apply,copy}=require('./model.cjs');
const {createNativeBridge,attachDesktopLayer}=require('./desktop-layer.cjs');
app.setName('四象限便利贴');
if(process.env.QUADRANT_TEST_DATA) app.setPath('userData',path.resolve(process.env.QUADRANT_TEST_DATA));
let main,bubble,state,store,undo=null,drag=null,geometryTimer,quitting=false;
const layers=new Map();
const layerRecords=[];
function layerReport(record){
  layerRecords.push({at:new Date().toISOString(),...record});if(layerRecords.length>100)layerRecords.shift();
  try{fs.writeFileSync(path.join(app.getPath('userData'),'window-layer-diagnostics.json'),JSON.stringify({version:app.getVersion(),platform:process.platform,arch:process.arch,records:layerRecords},null,2));}catch{}
}
const locked=app.requestSingleInstanceLock();
if(!locked) app.quit();
app.on('second-instance',()=>{const w=state?.IsBubble?bubble:main;w?.show();w?.focus();});
function payload(){return {state:copy(state),labels,canUndo:!!undo};}
function refresh(){for(const win of [main,bubble])if(win && !win.isDestroyed()) win.webContents.send('notes:refresh',payload());}
function showError(error){
  if(main && !main.isDestroyed()) main.webContents.send('notes:error',error.message);
  if(state?.IsBubble) dialog.showErrorBox('保存未完成',error.message);
}
function fit(bounds,minWidth,minHeight) {
  const desired={x:Math.round(Number.isFinite(bounds.x)?bounds.x:-100000),y:Math.round(Number.isFinite(bounds.y)?bounds.y:-100000),width:Math.round(bounds.width),height:Math.round(bounds.height)};
  const display=screen.getDisplayMatching(desired).workArea;
  desired.width=Math.min(Math.max(minWidth,desired.width),display.width);
  desired.height=Math.min(Math.max(minHeight,desired.height),display.height);
  if(desired.x<display.x || desired.x+desired.width>display.x+display.width) desired.x=Math.round(display.x+(display.width-desired.width)/2);
  if(desired.y<display.y || desired.y+desired.height>display.y+display.height) desired.y=Math.round(display.y+(display.height-desired.height)/2);
  return desired;
}
function recordBounds() {
  if(!state || !main || main.isDestroyed()) return;
  const b=main.getBounds();Object.assign(state,{Left:b.x,Top:b.y,Width:b.width,Height:b.height});
  if(bubble && !bubble.isDestroyed()) {const c=bubble.getBounds();Object.assign(state,{HasBubblePosition:true,BubbleLeft:c.x,BubbleTop:c.y});}
}
function saveGeometry(){clearTimeout(geometryTimer);geometryTimer=setTimeout(()=>{recordBounds();try{store.save(state);}catch(e){showError(e);}},300);}
function pin(){state.Pinned=true;for(const guard of layers.values())guard.ensure('pin');}
function mode(isBubble) {
  recordBounds();state.IsBubble=isBubble;
  try{store.save(state);}catch(e){showError(e);}
  if(isBubble){bubble.show();main.hide();}else{main.show();main.focus();bubble.hide();}
  refresh();
}
function secure(win) {
  win.webContents.setWindowOpenHandler(()=>({action:'deny'}));
  win.webContents.on('will-navigate',event=>event.preventDefault());
  win.webContents.session.setPermissionRequestHandler((_,__,callback)=>callback(false));
}
function createWindows() {
  const prefs={preload:path.join(__dirname,'preload.cjs'),contextIsolation:true,nodeIntegration:false,sandbox:true};
  // Use an editable regular window, then apply native stationary behavior after
  // Electron has configured its level. The desktop type loses these flags when
  // Chromium adds Managed in SetWindowLevel.
  const macDesktopOptions=process.platform==='darwin'?{fullscreenable:false}:{};
  main=new BrowserWindow({...macDesktopOptions,...fit({x:state.Left,y:state.Top,width:state.Width,height:state.Height},560,460),minWidth:560,minHeight:460,alwaysOnTop:state.Pinned,frame:false,show:false,backgroundColor:'#FAF9F6',title:'四象限便利贴',webPreferences:prefs});
  bubble=new BrowserWindow({...macDesktopOptions,...fit({x:state.HasBubblePosition?state.BubbleLeft:state.Left,y:state.HasBubblePosition?state.BubbleTop:state.Top,width:72,height:72},72,72),alwaysOnTop:true,resizable:false,frame:false,transparent:true,hasShadow:false,show:false,skipTaskbar:true,title:'四象限便利贴 · 悬浮球',webPreferences:prefs});
  secure(main);secure(bubble);
  let native;
  try{native=createNativeBridge();}catch(error){layerReport({error:error.message});dialog.showErrorBox('桌面常驻组件未加载','请完整解压新版应用后重试。事项仍会正常保存。\n'+error.message);}
  main.webContents.on('context-menu',(_,params)=>{
    if(params.isEditable) Menu.buildFromTemplate([{role:'undo',label:'撤销'},{role:'redo',label:'重做'},{type:'separator'},{role:'cut',label:'剪切'},{role:'copy',label:'复制'},{role:'paste',label:'粘贴'},{type:'separator'},{role:'selectAll',label:'全选'}]).popup({window:main});
  });
  for(const win of [main,bubble]) {
    if(process.platform==='darwin') {
      win.setVisibleOnAllWorkspaces(true,{visibleOnFullScreen:true});
    }
    win.setAlwaysOnTop(true,process.platform==='darwin'?'status':'floating');
    layers.set(win.id,attachDesktopLayer(win,{native,report:layerReport}));
    win.on('move',saveGeometry);win.on('resize',saveGeometry);
    win.on('close',event=>{if(!quitting){event.preventDefault();mode(true);}});
  }
  main.loadFile(path.join(__dirname,'index.html'));
  bubble.loadFile(path.join(__dirname,'bubble.html'));
  main.once('ready-to-show',()=>{if(!state.IsBubble) main.show();if(store.message) dialog.showMessageBox(main,{message:store.message,type:'info'});});
  bubble.once('ready-to-show',()=>{if(state.IsBubble) bubble.show();});
  bubble.webContents.on('context-menu',()=>Menu.buildFromTemplate([
    {label:'展开四象限',click:()=>mode(false)},
    {type:'separator'}, {label:'退出软件',click:()=>app.quit()}
  ]).popup({window:bubble}));
  screen.on('display-removed',()=>{
    main.setBounds(fit(main.getBounds(),560,460));bubble.setBounds(fit(bubble.getBounds(),72,72));
  });
}
function remember(action,before) {
  if(['complete','delete'].includes(action.type)) {
    const list=before.Quadrants[action.quadrant].Items;
    undo={kind:action.type,quadrant:action.quadrant,index:list.findIndex(x=>x.Id===action.id),item:copy(list.find(x=>x.Id===action.id))};
  } else if(['restore','deleteArchive'].includes(action.type)) {
    undo={kind:action.type,index:before.Archive.findIndex(x=>x.Id===action.id),item:copy(before.Archive.find(x=>x.Id===action.id))};
  }
}
function undoAction() {
  if(!undo) return payload();
  const next=copy(state),u=undo;
  if(u.kind==='complete') next.Archive=next.Archive.filter(x=>x.Id!==u.item.Id);
  if(u.kind==='complete'||u.kind==='delete') next.Quadrants[u.quadrant].Items.splice(u.index,0,copy(u.item));
  if(u.kind==='restore') next.Quadrants[u.item.QuadrantIndex].Items=next.Quadrants[u.item.QuadrantIndex].Items.filter(x=>x.Id!==u.item.Id);
  if(u.kind==='restore'||u.kind==='deleteArchive') next.Archive.splice(u.index,0,copy(u.item));
  store.save(next);state=next;undo=null;refresh();return payload();
}
async function exportData() {
  const result=await dialog.showSaveDialog(main,{title:'导出事项备份',defaultPath:`四象限备份-${new Date().toISOString().slice(0,10)}.json`,filters:[{name:'JSON 备份',extensions:['json']}]});
  if(result.canceled) return {canceled:true};
  fs.writeFileSync(result.filePath,JSON.stringify(state,null,2));return {ok:true};
}
async function importData() {
  const result=await dialog.showOpenDialog(main,{title:'导入 Mac 或 Windows 版事项',properties:['openFile'],filters:[{name:'JSON 备份',extensions:['json']}]});
  if(result.canceled) return {canceled:true};
  const file=result.filePaths[0];
  if(fs.statSync(file).size>32*1024*1024) throw Error('备份文件过大');
  const incoming=normalize(JSON.parse(fs.readFileSync(file,'utf8')));
  const count=incoming.Quadrants.reduce((n,q)=>n+q.Items.length,0);
  const confirm=await dialog.showMessageBox(main,{type:'question',message:`导入 ${count} 项待办和 ${incoming.Archive.length} 项归档？`,detail:'将替换当前事项。当前数据会先保存为独立备份。',buttons:['取消','导入'],defaultId:0,cancelId:0});
  if(confirm.response!==1) return {canceled:true};
  fs.writeFileSync(path.join(store.directory,`notes-before-import-${Date.now()}.json`),JSON.stringify(state,null,2),{flag:'wx'});
  const next={...state,Quadrants:incoming.Quadrants,Archive:incoming.Archive};
  store.save(next);state=next;undo=null;refresh();return {ok:true};
}
function checkSender(event){if(![main?.webContents.id,bubble?.webContents.id].includes(event.sender.id)) throw Error('无效窗口');}
function handle(channel,fn){ipcMain.handle(channel,async(event,...args)=>{checkSender(event);try{return await fn(...args);}catch(e){showError(e);return {error:e.message};}});}
function setupIPC() {
  ipcMain.on('notes:keep-front',event=>{checkSender(event);layers.get(BrowserWindow.fromWebContents(event.sender)?.id)?.schedule();});
  handle('notes:get',()=>payload());
  handle('notes:action',action=>{
    if(action?.type==='undo') return undoAction();
    const next=apply(copy(state),action);store.save(next);remember(action,state);state=next;return payload();
  });
  handle('notes:window',command=>{
    if(command==='collapse') mode(true);
    else if(command==='expand') mode(false);
    else if(command==='pin'){pin();store.save(state);refresh();}
    else if(command==='minimize') main.minimize();
    else if(command==='quit') app.quit();
    else if(command==='menu') Menu.buildFromTemplate([
      {label:'导出备份…',click:()=>exportData().catch(showError)},
      {label:'导入备份…',click:()=>importData().catch(showError)},
      {label:'打开数据文件夹',click:()=>shell.openPath(store.directory)},
      {type:'separator'}, {label:'收起为悬浮球',click:()=>mode(true)}
    ]).popup({window:main});
    return payload();
  });
  handle('notes:export',exportData);handle('notes:import',importData);
  ipcMain.on('notes:drag',(event,phase)=>{
    checkSender(event);
    const win=BrowserWindow.fromWebContents(event.sender);
    if(phase==='start') drag={id:win.id,start:screen.getCursorScreenPoint(),bounds:win.getBounds()};
    if(phase==='move' && drag?.id===win.id){const p=screen.getCursorScreenPoint();if(Math.abs(p.x-drag.start.x)+Math.abs(p.y-drag.start.y)>3)win.setPosition(drag.bounds.x+p.x-drag.start.x,drag.bounds.y+p.y-drag.start.y);}
    if(phase==='end') {drag=null;saveGeometry();}
  });
}
app.on('before-quit',event=>{
  if(quitting || !store || !state) return;
  clearTimeout(geometryTimer);recordBounds();
  try{store.save(state);quitting=true;}catch(e){event.preventDefault();showError(e);dialog.showMessageBox(main,{type:'error',message:'数据尚未保存，已取消退出。',detail:e.message});}
});
app.on('window-all-closed',()=>app.quit());
app.on('activate',()=>{if(main && !main.isDestroyed()) mode(false);});
if(locked) app.whenReady().then(()=>{
  store=new Store(app.getPath('userData'));
  try{state=store.load();}catch(e){dialog.showErrorBox('无法打开四象限便利贴',e.message);app.quit();return;}
  setupIPC();createWindows();
  const menus=[
    ...(process.platform==='darwin'?[{label:app.name,submenu:[{role:'about'},{type:'separator'},{role:'hide'},{role:'hideOthers'},{role:'unhide'},{type:'separator'},{role:'quit'}]}]:[]),
    {label:'文件',submenu:[{label:'导出备份…',click:()=>exportData().catch(showError)},{label:'导入备份…',click:()=>importData().catch(showError)}]},
    {label:'编辑',submenu:[{role:'undo'},{role:'redo'},{type:'separator'},{role:'cut'},{role:'copy'},{role:'paste'},{role:'selectAll'},{type:'separator'},{label:'撤销最近完成 / 删除',click:()=>{try{undoAction();}catch(e){showError(e);}}}]},
    {label:'窗口',submenu:[{label:'展开四象限',click:()=>mode(false)},{label:'收起为悬浮球',click:()=>mode(true)},{role:'minimize'}]}
  ];Menu.setApplicationMenu(Menu.buildFromTemplate(menus));
});
