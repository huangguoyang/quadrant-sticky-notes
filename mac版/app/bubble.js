const ball=document.getElementById('ball');let dragging=false;
function showCount(data){document.getElementById('count').textContent=data.state.Quadrants.reduce((n,q)=>n+q.Items.length,0);}
window.notes.get().then(showCount);window.notes.onRefresh(showCount);
ball.addEventListener('dblclick',()=>window.notes.window('expand'));
ball.addEventListener('keydown',event=>{if(event.key==='Enter'||event.key===' ')window.notes.window('expand');});
ball.addEventListener('pointerdown',event=>{if(event.button!==0)return;dragging=true;ball.setPointerCapture(event.pointerId);window.notes.drag('start');});
ball.addEventListener('pointermove',()=>{if(dragging)window.notes.drag('move');});
for(const name of ['pointerup','pointercancel','lostpointercapture']) ball.addEventListener(name,()=>{if(dragging){dragging=false;window.notes.drag('end');}});
