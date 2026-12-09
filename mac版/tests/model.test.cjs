const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const os=require('node:os');
const path=require('node:path');
const {defaults,normalize,apply,labels}=require('../app/model.cjs');
const {Store}=require('../app/store.cjs');
test('四象限完成、统一归档、恢复与删除',()=>{
  const s=defaults();
  for(let q=0;q<4;q++){const before=s.Quadrants[q].Items[0];apply(s,{type:'complete',quadrant:q,id:before.Id});assert.equal(s.Archive[0].Text,before.Text);assert.equal(s.Archive[0].QuadrantIndex,q);assert.ok(Date.parse(s.Archive[0].CompletedAt));}
  assert.equal(s.Archive.length,4);
  const restored=s.Archive[0];apply(s,{type:'restore',id:restored.Id});assert.ok(s.Quadrants[3].Items.find(x=>x.Id===restored.Id));
  apply(s,{type:'deleteArchive',id:s.Archive[0].Id});assert.equal(s.Archive.length,2);
  apply(s,{type:'delete',quadrant:3,id:restored.Id});assert.equal(s.Quadrants[3].Items.length,1);
});
test('编辑、中文草稿、新增及空白输入',()=>{const s=defaults();apply(s,{type:'edit',quadrant:0,id:s.Quadrants[0].Items[0].Id,text:'中文与 emoji ✅\n换行'});apply(s,{type:'draft',quadrant:2,text:'未提交草稿'});apply(s,{type:'add',quadrant:2,text:' 新任务 '});assert.equal(s.Quadrants[2].Draft,'');assert.equal(s.Quadrants[2].Items.at(-1).Text,'新任务');const count=s.Quadrants[2].Items.length;apply(s,{type:'add',quadrant:2,text:'  '});assert.equal(s.Quadrants[2].Items.length,count);assert.match(s.Quadrants[0].Items[0].Text,/✅/);});
test('v1 迁移保留自定义内容，显示标题始终由固定标签提供',()=>{const s=defaults();s.Version=1;s.Quadrants.forEach((q,i)=>{q.Title='用户旧标题';q.Text=labels[i][2]+'\n• 用户事项\n其他内容';});const n=normalize(s);assert.equal(n.Version,2);assert.deepEqual(n.Quadrants[0].Items.map(x=>x.Text),['用户事项','其他内容']);assert.equal(labels[0][0],'重要且紧急');});
test('损坏格式、重复 ID、越界操作不会静默吞数据',()=>{const s=defaults();s.Quadrants[1].Items[0].Id=s.Quadrants[0].Items[0].Id;assert.throws(()=>normalize(s));assert.throws(()=>apply(defaults(),{type:'complete',quadrant:9,id:'a'}));assert.throws(()=>apply(defaults(),{type:'deleteArchive',id:'missing'}));});
test('本地保存草稿、几何状态与归档，备份恢复且保留原损坏文件',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'quadrant-store-'));try{const st=new Store(dir);const s=st.load();s.Quadrants[0].Draft='草稿';s.IsBubble=true;s.Pinned=true;apply(s,{type:'complete',quadrant:0,id:s.Quadrants[0].Items[0].Id});st.save(s);st.save(s);assert.deepEqual(new Store(dir).load(),s);fs.writeFileSync(st.file,'{corrupt');const recovered=new Store(dir);assert.deepEqual(recovered.load(),s);assert.match(recovered.message,/备份/);assert.ok(fs.readdirSync(dir).some(x=>x.startsWith('notes-damaged-')));assert.deepEqual(JSON.parse(fs.readFileSync(st.file+'.bak','utf8')),s);fs.writeFileSync(st.file,'bad');fs.writeFileSync(st.file+'.bak','bad');assert.throws(()=>new Store(dir).load(),/原文件已保留/);}finally{fs.rmSync(dir,{recursive:true,force:true});}});
test('迁移时原始 v1 文件单独留存',()=>{const dir=fs.mkdtempSync(path.join(os.tmpdir(),'quadrant-migrate-'));try{const s=defaults();s.Version=1;s.Quadrants.forEach(q=>q.Text='• 保留任务');fs.writeFileSync(path.join(dir,'notes.json'),JSON.stringify(s));assert.equal(new Store(dir).load().Version,2);const saved=fs.readdirSync(dir).find(x=>x.startsWith('notes-v1-before-upgrade-'));assert.ok(saved);assert.equal(JSON.parse(fs.readFileSync(path.join(dir,saved))).Version,1);}finally{fs.rmSync(dir,{recursive:true,force:true});}});

test('旧版关闭置顶的记录也升级为固定置顶',()=>{const s=defaults();s.Pinned=false;assert.equal(normalize(s).Pinned,true);});
