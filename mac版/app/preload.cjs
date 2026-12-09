const {contextBridge,ipcRenderer}=require('electron');
window.addEventListener('DOMContentLoaded',()=>{
  document.addEventListener('focusin',()=>ipcRenderer.send('notes:keep-front'),true);
});
contextBridge.exposeInMainWorld('notes', {
  get:()=>ipcRenderer.invoke('notes:get'),
  action:action=>ipcRenderer.invoke('notes:action',action),
  window:command=>ipcRenderer.invoke('notes:window',command),
  drag:phase=>ipcRenderer.send('notes:drag',phase),
  export:()=>ipcRenderer.invoke('notes:export'),
  import:()=>ipcRenderer.invoke('notes:import'),
  onRefresh:callback=>{ipcRenderer.on('notes:refresh',(_,data)=>callback(data));},
  onError:callback=>{ipcRenderer.on('notes:error',(_,message)=>callback(message));}
});
