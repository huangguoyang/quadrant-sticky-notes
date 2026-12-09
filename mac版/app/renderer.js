let data,view='tasks',chain=Promise.resolve();
const $=id=>document.getElementById(id);
function element(tag,className,text){const e=document.createElement(tag);if(className)e.className=className;if(text!==undefined)e.textContent=text;return e;}
function status(message,error=false){$('status').textContent=message;$('status').classList.toggle('error',error);}
function resize(input){input.style.height='auto';input.style.height=input.scrollHeight+'px';}
function perform(action,{render=true,after}={}) {
  status('正在保存…');
  chain=chain.then(async()=>{
    const result=await window.notes.action(action);
    if(result.error){status('保存失败：'+result.error,true);return;}
    data=result;if(render)renderAll();else renderCounts();status('已保存到本机');after?.();
  }).catch(error=>status('保存失败：'+error.message,true));
  return chain;
}
function renderCounts(){
  $('taskCount').textContent=data.state.Quadrants.reduce((n,q)=>n+q.Items.length,0);
  $('archiveCount').textContent=data.state.Archive.length;
  $('undo').disabled=!data.canUndo;
  $('pin').textContent='● 始终置顶';
}
function makeTask(task,qi){
  const row=element('div','item');row.dataset.id=task.Id;
  const check=element('input','check');check.type='checkbox';check.setAttribute('aria-label','完成：'+task.Text);
  check.addEventListener('change',()=>perform({type:'complete',quadrant:qi,id:task.Id}));
  const text=element('textarea','task-text');text.value=task.Text;text.rows=1;text.spellcheck=false;text.setAttribute('aria-label','编辑事项');
  text.addEventListener('input',()=>{resize(text);perform({type:'edit',quadrant:qi,id:task.Id,text:text.value},{render:false});});
  const remove=element('button','delete','×');remove.title='删除事项';remove.setAttribute('aria-label','删除：'+task.Text);remove.addEventListener('click',()=>perform({type:'delete',quadrant:qi,id:task.Id}));
  row.append(check,text,remove);return row;
}
function renderTasks(){
  const scrolls=[...document.querySelectorAll('.items')].map(x=>x.scrollTop);
  $('tasks').replaceChildren();
  data.state.Quadrants.forEach((q,qi)=>{
    const card=element('section','quadrant q'+qi);card.dataset.quadrant=qi;
    const head=element('div','qhead');
    const title=element('div','qtitle');title.append(element('small','',String(qi+1).padStart(2,'0')),element('h2','',data.labels[qi][0]));
    head.append(title,element('p','strategy',data.labels[qi][1]),element('p','description',data.labels[qi][2]));
    const items=element('div','items');q.Items.forEach(task=>items.append(makeTask(task,qi)));
    const add=element('form','new-task');const draft=element('textarea');draft.rows=1;draft.placeholder='添加事项，按回车确认';draft.value=q.Draft;draft.maxLength=100000;draft.setAttribute('aria-label',data.labels[qi][0]+'：添加事项');
    draft.addEventListener('input',()=>perform({type:'draft',quadrant:qi,text:draft.value},{render:false}));
    const plus=element('button','','+');plus.title='添加事项';plus.type='submit';
    draft.addEventListener('keydown',event=>{if(event.key==='Enter'&&!event.shiftKey&&!event.isComposing){event.preventDefault();add.requestSubmit();}});
    add.addEventListener('submit',event=>{event.preventDefault();if(!draft.value.trim())return;perform({type:'add',quadrant:qi,text:draft.value},{after:()=>document.querySelector(`[data-quadrant="${qi}"] .new-task textarea`)?.focus()});});
    add.append(draft,plus);card.append(head,items,add);$('tasks').append(card);items.scrollTop=scrolls[qi]||0;
  });
  requestAnimationFrame(()=>document.querySelectorAll('.task-text').forEach(resize));
}
function dateKey(iso){const date=new Date(iso);return `${date.getFullYear()}年${date.getMonth()+1}月${date.getDate()}日`;}
function renderArchive(){
  const filter=$('filter').value;const list=$('archiveList');list.replaceChildren();
  const items=[...data.state.Archive].filter(x=>filter==='all'||x.QuadrantIndex===Number(filter)).sort((a,b)=>Date.parse(b.CompletedAt)-Date.parse(a.CompletedAt));
  if(!items.length){const empty=element('div','empty');empty.append(element('strong','','还没有完成记录'),element('span','','勾选事项后，会自动归档到这里。'));list.append(empty);return;}
  let day;
  items.forEach(task=>{
    const key=dateKey(task.CompletedAt);
    if(day!==key){list.append(element('h3','day-title',key));day=key;}
    const row=element('div','archive-row');row.dataset.id=task.Id;
    const content=element('div','archive-content');content.append(element('div','archive-text',task.Text),element('div','archive-meta',data.labels[task.QuadrantIndex][0]+' · '+new Date(task.CompletedAt).toLocaleTimeString('zh-CN',{hour:'2-digit',minute:'2-digit',hour12:false})));
    const restore=element('button','restore','恢复');restore.title='恢复到原象限';restore.onclick=()=>perform({type:'restore',id:task.Id});
    const remove=element('button','delete','×');remove.title='删除归档';remove.setAttribute('aria-label','删除归档：'+task.Text);remove.onclick=()=>perform({type:'deleteArchive',id:task.Id});
    row.append(element('span','archive-check','✓'),content,restore,remove);list.append(row);
  });
}
function renderAll(){renderCounts();renderTasks();renderArchive();}
function switchView(next){view=next;$('tasks').hidden=view!=='tasks';$('archive').hidden=view!=='archive';$('tasksTab').classList.toggle('active',view==='tasks');$('archiveTab').classList.toggle('active',view==='archive');if(view==='tasks')requestAnimationFrame(()=>document.querySelectorAll('.task-text').forEach(resize));}
$('tasksTab').onclick=()=>switchView('tasks');$('archiveTab').onclick=()=>switchView('archive');$('filter').onchange=renderArchive;
$('undo').onclick=()=>perform({type:'undo'});
for(const command of ['menu','collapse','minimize']) $(command).onclick=()=>{chain=chain.then(()=>window.notes.window(command));};
$('close').onclick=()=>{chain=chain.then(()=>window.notes.window('collapse'));};
document.addEventListener('dblclick',event=>{
  if(event.target.closest('button,input,textarea,select,.item,.archive-row'))return;
  if(event.target.closest('.surface,footer')) chain=chain.then(()=>window.notes.window('collapse'));
});
let dragging=false;
$('header').addEventListener('pointerdown',event=>{if(event.button!==0||event.target.closest('button'))return;dragging=true;$('header').setPointerCapture(event.pointerId);window.notes.drag('start');});
$('header').addEventListener('pointermove',()=>{if(dragging)window.notes.drag('move');});
for(const name of ['pointerup','pointercancel','lostpointercapture']) $('header').addEventListener(name,()=>{if(dragging){dragging=false;window.notes.drag('end');}});
window.notes.onRefresh(next=>{chain=chain.then(()=>{data=next;renderAll();});});
window.notes.onError(message=>status('保存失败：'+message,true));
window.notes.get().then(result=>{data=result;data.labels.forEach(([title],i)=>{const option=element('option','',title);option.value=i;$('filter').append(option);});renderAll();});
