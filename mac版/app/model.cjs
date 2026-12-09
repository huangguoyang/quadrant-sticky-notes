const { randomUUID } = require('node:crypto');
const labels = [
  ['重要且紧急', '立刻做 · Do', '优先处理，亲自完成。'],
  ['重要不紧急', '计划做 · Plan', '重点投入，为长期留出时间。'],
  ['紧急不重要', '授权 / 简化做 · Delegate', '能交出去就交，减少打断。'],
  ['不重要不紧急', '尽量不做 · Delete', '果断砍掉，把时间还给自己。']
];
const examples = [['到截止时间的任务','突发问题与危机'], ['规划、学习与提升','健身、关系维护与预防'], ['临时会议、电话与消息','别人的急事'], ['无目的刷手机与闲聊','无效加班']];
const item = Text => ({Id:randomUUID().replaceAll('-', ''), Text});
const copy = value => JSON.parse(JSON.stringify(value));
function defaults() {
  return {Version:2, Quadrants:labels.map(([Title,Strategy],i)=>({Title,Strategy,Text:'',Draft:'',Items:examples[i].map(item)})), Archive:[], Left:-100000, Top:-100000, Width:740, Height:610, Pinned:true, IsBubble:false, HasBubblePosition:false, BubbleLeft:0, BubbleTop:0};
}
function normalize(raw) {
  const state = copy(raw);
  if (!state || ![1,2].includes(state.Version) || !Array.isArray(state.Quadrants) || state.Quadrants.length!==4) throw Error('不支持的数据格式');
  state.Quadrants.forEach((q,i)=>{
    if (!q || typeof q!=='object') throw Error('象限数据损坏');
    if (state.Version===1) q.Items=String(q.Text||'').split(/\r?\n|\r/).map(s=>s.trim()).filter(s=>s && s!==labels[i][2]).map(s=>s.replace(/^•\s*/, '')).filter(Boolean).map(item);
    if (!Array.isArray(q.Items)) throw Error('事项列表损坏');
    q.Items.forEach(x=>{if (!x || typeof x.Text!=='string') throw Error('事项数据损坏'); x.Id=x.Id || item('').Id;});
    q.Draft=typeof q.Draft==='string'?q.Draft:'';
  });
  state.Archive ??= [];
  if (!Array.isArray(state.Archive)) throw Error('归档数据损坏');
  state.Archive.forEach(x=>{
    if (!x || typeof x.Text!=='string' || !Number.isInteger(x.QuadrantIndex) || x.QuadrantIndex<0 || x.QuadrantIndex>3 || !Number.isFinite(Date.parse(x.CompletedAt))) throw Error('归档数据损坏');
    x.Id=x.Id || item('').Id;
  });
  const ids=[...state.Quadrants.flatMap(q=>q.Items),...state.Archive].map(x=>x.Id);
  if (ids.some(x=>typeof x!=='string') || new Set(ids).size!==ids.length) throw Error('事项标识重复或损坏');
  state.Width=Math.max(560,Number.isFinite(state.Width)?state.Width:740);
  state.Height=Math.max(460,Number.isFinite(state.Height)?state.Height:610);
  state.Pinned=true;
  state.Version=2;
  return state;
}
function apply(state, action) {
  if (!action || typeof action.type!=='string') throw Error('无效操作');
  const qi=action.quadrant;
  const q=Number.isInteger(qi) && qi>=0 && qi<4 ? state.Quadrants[qi] : null;
  if (['add','edit','draft','complete','delete'].includes(action.type) && !q) throw Error('无效象限');
  if (['add','edit','draft'].includes(action.type) && (typeof action.text!=='string' || action.text.length>100000)) throw Error('文字长度超出限制');
  let index;
  if (['edit','complete','delete'].includes(action.type)) {
    index=q.Items.findIndex(x=>x.Id===action.id);
    if (index<0) throw Error('未找到事项');
  }
  switch(action.type) {
    case 'draft': q.Draft=action.text; break;
    case 'add': if (action.text.trim()) {q.Items.push(...action.text.split(/\r?\n|\r/).map(s=>s.trim()).filter(Boolean).map(item)); q.Draft='';} break;
    case 'edit': q.Items[index].Text=action.text; break;
    case 'complete': {
      const [x]=q.Items.splice(index,1);
      state.Archive.unshift({...x,QuadrantIndex:qi,QuadrantTitle:labels[qi][0],CompletedAt:new Date().toISOString()}); break;
    }
    case 'delete': q.Items.splice(index,1); break;
    case 'restore': case 'deleteArchive': {
      index=state.Archive.findIndex(x=>x.Id===action.id);
      if (index<0) throw Error('未找到归档事项');
      const [x]=state.Archive.splice(index,1);
      if (action.type==='restore') state.Quadrants[x.QuadrantIndex].Items.push({Id:x.Id,Text:x.Text});
      break;
    }
    default: throw Error('不支持的操作');
  }
  return state;
}
module.exports={labels,defaults,normalize,apply,copy};
