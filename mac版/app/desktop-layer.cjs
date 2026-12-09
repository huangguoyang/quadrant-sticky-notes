'use strict';

// NSWindowCollectionBehavior groups are mutually exclusive. Chromium 156's
// SetWindowLevel ORs in Managed, which conflicts with Stationary. Apply this
// AFTER Electron changes the window level, including activation/restoration.
const requiredBehavior=1|16|64|256|262144;
const conflictingBehavior=2|4|8|32|128|512|2048|65536|131072;
function desktopBehavior(current){return (current&~conflictingBehavior)|requiredBehavior;}

function createNativeBridge(platform=process.platform) {
  if(!['darwin','win32'].includes(platform))return null;
  const koffi=require('koffi');
  if(platform==='darwin') {
    const objc=koffi.load('/usr/lib/libobjc.A.dylib');
    const system=koffi.load('/usr/lib/libSystem.B.dylib');
    const isMainThread=system.func('int pthread_main_np(void)');
    const selector=objc.func('void *sel_registerName(const char *name)');
    // Use typed, non-variadic objc_msgSend signatures on both Intel and arm64.
    const pointer=objc.func('objc_msgSend','void *',['void *','void *']);
    const integer=objc.func('objc_msgSend','int64_t',['void *','void *']);
    const unsigned=objc.func('objc_msgSend','uint64_t',['void *','void *']);
    const boolean=objc.func('objc_msgSend','uint8_t',['void *','void *']);
    const setInteger=objc.func('objc_msgSend','void',['void *','void *','int64_t']);
    const setUnsigned=objc.func('objc_msgSend','void',['void *','void *','uint64_t']);
    const setBoolean=objc.func('objc_msgSend','void',['void *','void *','uint8_t']);
    const names=['window','level','setLevel:','collectionBehavior','setCollectionBehavior:',
      'canHide','setCanHide:','hidesOnDeactivate','setHidesOnDeactivate:','isKeyWindow'];
    const sel=Object.fromEntries(names.map(name=>[name,selector(name)]));
    function nativeWindow(win){
      if(!isMainThread())throw Error('AppKit window access must run on the main thread');
      const handle=win.getNativeWindowHandle();
      if(handle.length!==8)throw Error('Unexpected macOS NSView handle');
      const native=pointer(handle.readBigUInt64LE(),sel.window);
      if(!native)throw Error('NSView has no NSWindow');
      return native;
    }
    function read(win){
      const w=nativeWindow(win);
      return {level:Number(integer(w,sel.level)),behavior:Number(unsigned(w,sel.collectionBehavior)),
        canHide:!!boolean(w,sel.canHide),hidesOnDeactivate:!!boolean(w,sel.hidesOnDeactivate),key:!!boolean(w,sel.isKeyWindow)};
    }
    return {read,ensure(win){
      const before=read(win),w=nativeWindow(win);
      // Status level stays above ordinary apps while allowing native menus/IME.
      if(before.level!==25)setInteger(w,sel['setLevel:'],25);
      const behavior=desktopBehavior(before.behavior);
      if(behavior!==before.behavior)setUnsigned(w,sel['setCollectionBehavior:'],behavior);
      if(before.canHide)setBoolean(w,sel['setCanHide:'],0);
      if(before.hidesOnDeactivate)setBoolean(w,sel['setHidesOnDeactivate:'],0);
      const after=read(win);
      if(after.level!==25||after.behavior!==desktopBehavior(after.behavior)||after.canHide||after.hidesOnDeactivate)
        throw Error('macOS rejected desktop window properties');
      return {before,after,changed:before.level!==after.level||before.behavior!==after.behavior||before.canHide!==after.canHide||before.hidesOnDeactivate!==after.hidesOnDeactivate};
    }};
  }
  const user=koffi.load('user32.dll');
  const get=user.func('int32_t __stdcall GetWindowLongW(void *window, int index)');
  const set=user.func('int32_t __stdcall SetWindowLongW(void *window, int index, int32_t value)');
  const position=user.func('int __stdcall SetWindowPos(void *window, void *after, int x, int y, int width, int height, uint32_t flags)');
  const hwnd=win=>{const b=win.getNativeWindowHandle();return b.length===8?b.readBigUInt64LE():BigInt(b.readUInt32LE());};
  const read=win=>({topmost:!!(get(hwnd(win),-20)&8),minimizable:!!(get(hwnd(win),-16)&0x20000)});
  return {read,ensure(win){
    const before=read(win),h=hwnd(win);
    if(before.minimizable){set(h,-16,get(h,-16)&~0x20000);position(h,0n,0,0,0,0,1|2|4|16|32);}
    if(!before.topmost&&!position(h,-1n,0,0,0,0,1|2|16))throw Error('SetWindowPos failed');
    const after=read(win);
    if(!after.topmost)throw Error('Windows rejected native topmost state');
    return {before,after,changed:before.topmost!==after.topmost||before.minimizable!==after.minimizable};
  }};
}

function attachDesktopLayer(win,{native,report=()=>{},platform=process.platform}={}) {
  let closed=false,pending=null,applying=false;
  function ensure(reason='check') {
    if(closed||win.isDestroyed()||applying||win.isMinimized())return;
    applying=true;
    try {
      if(!win.isAlwaysOnTop())win.setAlwaysOnTop(true,platform==='darwin'?'status':'floating');
      const result=native?.ensure(win);
      if(result?.changed||reason==='created')report({reason,window:win.id,...result});
    }catch(error){report({reason,window:win.id,error:error.message});}
    finally{applying=false;}
  }
  function schedule(){
    if(closed||pending!==null||applying)return;
    pending=setTimeout(()=>{pending=null;ensure('focus-or-window-change');},0);
  }
  for(const event of ['show','hide','focus','blur','restore','always-on-top-changed'])win.on(event,schedule);
  win.webContents.on('focus',schedule);
  win.webContents.on('before-input-event',schedule);
  // Native readback catches OS changes that do not emit Electron events. No
  // activate/show/moveTop calls: this must never steal typing from another app.
  // macOS may report an Expose-occluded window as invisible. Keep checking its
  // properties too; ensure never shows a deliberately hidden main window/ball.
  const timer=setInterval(()=>ensure('native-readback'),1000);
  timer.unref();
  win.once('closed',()=>{closed=true;clearTimeout(pending);clearInterval(timer);});
  ensure('created');
  return {ensure,schedule,read:()=>native?.read(win)};
}
module.exports={desktopBehavior,createNativeBridge,attachDesktopLayer};
