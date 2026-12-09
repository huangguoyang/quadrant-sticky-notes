const fs=require('node:fs');
const path=require('node:path');
const {normalize,defaults}=require('./model.cjs');
class Store {
  constructor(directory) {this.directory=directory;this.file=path.join(directory,'notes.json');this.recovered=false;this.message='';}
  load() {
    fs.mkdirSync(this.directory,{recursive:true});
    if (!fs.existsSync(this.file) && !fs.existsSync(this.file+'.bak')) return defaults();
    let raw;
    try {raw=fs.readFileSync(this.file,'utf8');normalize(JSON.parse(raw));}
    catch(primaryError) {
      try {raw=fs.readFileSync(this.file+'.bak','utf8');normalize(JSON.parse(raw));}
      catch {throw Error('无法读取事项文件，原文件已保留。请检查 notes.json 或从导出的备份恢复。\n'+primaryError.message);}
      if(fs.existsSync(this.file)) fs.copyFileSync(this.file,path.join(this.directory,`notes-damaged-${Date.now()}.json`));
      this.recovered=true;this.message='已从上次备份恢复，原始文件已保留。';
    }
    const parsed=JSON.parse(raw);
    if(parsed.Version===1) fs.writeFileSync(path.join(this.directory,`notes-v1-before-upgrade-${Date.now()}.json`),raw,{flag:'wx'});
    const state=normalize(parsed);
    if(parsed.Version===1 || this.recovered) this.save(state);
    return state;
  }
  save(state) {
    const serialized=JSON.stringify(normalize(state),null,2);
    const temp=this.file+'.tmp';
    const fd=fs.openSync(temp,'w');
    try {fs.writeFileSync(fd,serialized,'utf8');fs.fsyncSync(fd);} finally {fs.closeSync(fd);}
    if (fs.existsSync(this.file) && !this.recovered) fs.copyFileSync(this.file,this.file+'.bak');
    fs.renameSync(temp,this.file);
    this.recovered=false;
  }
}
module.exports={Store};
