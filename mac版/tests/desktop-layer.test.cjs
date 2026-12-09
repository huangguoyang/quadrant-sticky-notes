const {test}=require('node:test');
const assert=require('node:assert/strict');
const {EventEmitter}=require('node:events');
const {desktopBehavior,attachDesktopLayer}=require('../app/desktop-layer.cjs');
test('Chromium Managed/transient flags cannot coexist with stationary desktop behavior',()=>{
  for(const current of [0,1|4|16|64,1|8|256,65536|128|32,131072|2|512,2048|4096]){
    const result=desktopBehavior(current);
    assert.equal(result&16,16);assert.equal(result&(4|8),0);
    assert.equal(result&262144,262144);assert.equal(result&(65536|131072),0);
    assert.equal(result&1,1);assert.equal(result&256,256);
    assert.equal(result&(2|32|128|512|2048),0);
    assert.equal(desktopBehavior(result),result);
  }
});
function fixture(){
  const win=new EventEmitter();win.webContents=new EventEmitter();win.id=1;
  let level=0,behavior=4,minimized=false,closed=false,calls=0;
  win.isDestroyed=()=>closed;win.isMinimized=()=>minimized;win.isVisible=()=>true;
  win.isAlwaysOnTop=()=>level>0;
  win.setAlwaysOnTop=()=>{level=25;behavior|=4;};
  // These must never be called by background/focus maintenance.
  for(const name of ['focus','show','showInactive','moveTop','setFocusable'])win[name]=()=>{throw Error('unexpected '+name);};
  const native={ensure(){calls++;level=25;behavior=desktopBehavior(behavior);return {changed:true};}};
  attachDesktopLayer(win,{native,platform:'darwin'});
  return {win,reset(){level=0;behavior=4;},mini(v){minimized=v;},state:()=>({level,behavior,calls}),close(){closed=true;win.emit('closed');}};
}
test('Focus and input repair native layer after framework writes, without activating',async()=>{
  const f=fixture();f.reset();f.win.emit('focus');f.win.webContents.emit('before-input-event');
  await new Promise(r=>setTimeout(r,20));
  assert.equal(f.state().level,25);assert.equal(f.state().behavior&4,0);assert.equal(f.state().calls,2);f.close();
});
test('Explicit minimize is respected; restore reapplies; closed windows cancel queued repair',async()=>{
  const f=fixture();f.mini(true);f.reset();f.win.emit('blur');await new Promise(r=>setTimeout(r,20));
  assert.equal(f.state().level,0);f.mini(false);f.win.emit('restore');await new Promise(r=>setTimeout(r,20));
  assert.equal(f.state().level,25);f.reset();f.win.emit('focus');f.close();await new Promise(r=>setTimeout(r,20));
  assert.equal(f.state().level,0);
});
test('Expose hide notifications still repair properties without revealing a hidden window',async()=>{
  const f=fixture();f.win.isVisible=()=>false;f.reset();f.win.emit('hide');
  await new Promise(r=>setTimeout(r,20));assert.equal(f.state().behavior&4,0);assert.equal(f.state().level,25);
  f.reset();await new Promise(r=>setTimeout(r,1100));assert.equal(f.state().level,25);f.close();
});
