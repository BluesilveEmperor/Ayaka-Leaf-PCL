'use strict';
const $=id=>document.getElementById(id);
const native=location.origin==='https://gallery.ayaka.invalid' && window.chrome?.webview;
const hosted=/^https?:$/.test(location.protocol)&&location.pathname.startsWith('/ayaka-gallery/');
const canCreate=native||hosted;
const names={b:'本科',m:'硕士',d:'博士',x:'通用'};
const kinds={all:'全部模板',school:'高校论文',thesis:'通用学位论文',exam:'教学考试',contest:'竞赛报告',journal:'期刊投稿'};
const modes={all:'全部方式',local:'本地可用',cloud:'按需下载',release:'上游下载',source:'查看来源'};
const labels={b:'本科 本科生 学士 毕设 学士学位 undergraduate bachelor',m:'硕士 研究生 硕士生 硕士研究生 master',d:'博士 研究生 博士生 博士研究生 doctor phd',x:''};
const palette=[['#f2ebe9','#8b4737'],['#e8eef4','#315c83'],['#edf1e9','#41633c'],['#f4f0e5','#775a2c'],['#eeeaf4','#634a86'],['#e4f1ef','#276356']];
const rows=new Map(catalog.map((r,i)=>[r.key,{...r,color:palette[i%palette.length]}]));
const schools=catalog.filter(r=>r.kind==='school');
const journals=catalog.filter(r=>r.kind==='journal');
const journalFilters={subject:'全部学科',publisher:'出版社 / 系列',layout:'全部版式'};
const engine=o=>o.engine==='pdflatex'?'pdfLaTeX':'XeLaTeX';
const isJournalView=()=>tab==='journals'||kind==='journal';
for(const [id,label] of Object.entries(journalFilters)){
 const options=new Set(journals.flatMap(r=>id==='subject'?r.subjects:r[id]));
 $(id).add(new Option(label,''));
 for(const option of [...options].sort((a,b)=>a.localeCompare(b,'zh-CN')))$(id).add(new Option(option,option));
 $(id).onchange=()=>{page=1;render()};
}
function matchesFilters(r){
 return (!$('subject').value||r.subjects.includes($('subject').value))&&
  (!$('publisher').value||r.publisher===$('publisher').value)&&
  (!$('layout').value||r.layout===$('layout').value);
}
function clearJournalFilters(){for(const id in journalFilters)$(id).value=''}
const storageKey='ayaka.gallery.saved.v1';
let saved=new Set(),memory=false;
try{saved=new Set(JSON.parse(localStorage.getItem(storageKey)||'[]').filter(key=>rows.has(key)))}catch{memory=true}
let tab='all',kind='all',mode='all',degree='all',page=1,selected,active,busy=false;
const size=12;
const icon=name=>'<svg class="i" aria-hidden="true"><use href="#'+name+'"/></svg>';
const esc=text=>String(text).replace(/[&<>"']/g,x=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[x]));
const media=id=>canCreate?'preview/'+id+'.png':'data:image/png;base64,'+localAssets[id][0];
const how=o=>o.files?'cloud':o.id?'local':o.download?'release':'source';
const originLabels={standalone:'无上游模板',example:'自编示例',collected:'仓库收录'};
const originKind=(r,o)=>o.noUpstream?'standalone':o.revision?'collected':r.classRepo?'example':'';
function originTag(r,o){
 const type=originKind(r,o);
 return type?'<span class="tag '+type+'">'+originLabels[type]+'</span>':'';
}
const colors=r=>'style="--bg:'+r.color[0]+';--accent:'+r.color[1]+'"';
const archiveLink=(url,text)=>'<a class="outline" target="_blank" rel="noopener noreferrer" href="'+esc(url)+'">'+icon('open')+text+'</a>';
const byName=(a,b)=>a.r.title.localeCompare(b.r.title,'zh-CN');
const clean=s=>s.normalize('NFKC').toLowerCase().replace(/[\s·&.,:，。＆–—-]/g,'');
const codes=new Set(journals.flatMap(r=>r.venues.map(v=>clean(v.split(' · ')[0]))));
function match(r,l,terms){
 const o=r.options[l],school=r.kind==='school';
 const word=clean([r.title,r.alias,r.city,o.package,originLabels[originKind(r,o)],o.revision?'LaTeX-Templates-Collected BluesilveEmperor':'',kinds[r.kind],r.publisher,r.layout,r.subjects?.join(' '),r.kind==='journal'?'期刊投稿 journal '+(o.id?engine(o):''):'',school?'毕业论文 学位论文 thesis '+labels[l]:'',school?'':o.note].join(' '));
 return terms.every(t=>{
  let term=clean(t);
  if(school)term=term.replace(/(本科生|本科|学士|硕士研究生|博士研究生|硕士|博士|研究生)(?:毕业设计|学位论文|毕业论文|论文)?$/,(m,level)=>{
   if(!labels[l].includes(level))return '\u0000';
   return '';
  });
  if(r.kind==='journal'&&/^[a-z]{2,4}$/.test(term)&&codes.has(term))
   return r.venues.some(v=>clean(v.split(' · ')[0])===term);
  return word.includes(term);
 });
}
function candidates(){
 const terms=$('q').value.trim().split(/\s+/).filter(Boolean);
 return [...rows.values()].filter(r=>tab==='saved'?saved.has(r.key):tab==='schools'?r.kind==='school':tab==='journals'?r.kind==='journal':true)
 .map(r=>({r,keys:Object.keys(r.options).filter(l=>(degree==='all'||l===degree)&&match(r,l,terms))})).filter(e=>e.keys.length);
}
function entries(base,k=kind,m=mode){
 return base.filter(({r})=>(k==='all'||k===r.kind)&&(!(k==='journal'&&r.kind==='journal')||matchesFilters(r))).map(({r,keys})=>({r,keys:keys.filter(l=>m==='all'||how(r.options[l])===m)})).filter(e=>e.keys.length);
}
function card({r,keys}){
 const l=keys[0],o=r.options[l],access=how(o);
 const open='data-open="'+r.key+'" data-level="'+l+'"';
 const journal=r.kind==='journal';
 const query=clean($('q').value);
 const matched=journal&&query?r.venues.find(v=>clean(v).includes(query)):null;
 const previewCodes=journal?r.venues.map(v=>v.split(' · ')[0]).filter(v=>/^[A-Z][A-Za-z0-9]{1,5}$/.test(v)):[];
 const meta=journal?(matched||(previewCodes.length>=2?previewCodes.slice(0,3).join(' · '):r.subjects.slice(0,2).join(' · '))):'';
 const desc=journal?esc(meta):r.kind==='school'?keys.map(k=>names[k]).join(' · ')+'　'+r.city:kinds[r.kind]+' · XeLaTeX';
 if(tab==='schools')return '<button class="row" '+open+'>'+icon('college')+'<b>'+esc(r.title)+'</b>'+originTag(r,o)+'<span>'+desc+'</span></button>';
 return '<article class="card'+(journal?' journalCard':'')+'" '+colors(r)+'><button class="cover" '+open+' aria-label="查看'+esc(r.title)+'详情">'+
 (o.id?'<img loading="lazy" src="'+media(o.id)+'" alt="'+esc(r.title)+(journal?'':names[l])+'首页">':lettering(r))+
 '</button><button class="save icon '+(saved.has(r.key)?'on':'')+'" data-save="'+r.key+'" aria-pressed="'+saved.has(r.key)+'" aria-label="收藏'+esc(r.title)+'">'+icon('book')+'</button>'+
 '<div class="cardbody">'+(journal?'<div class="journalMeta">'+esc(r.publisher)+'<span>'+esc(r.layout)+'</span></div>':'')+'<button class="cardtitle" '+open+'>'+esc(r.title)+'</button><p>'+desc+originTag(r,o)+'</p><div><span class="pkg">'+esc(o.package)+(journal&&o.id?' · '+engine(o):'')+'</span><span class="tag '+access+'">'+(o.id?'':icon(o.download?'down':'open'))+modes[access]+'</span></div></div></article>';
}
function lettering(r){
 if(r.kind==='journal')return '<div class="lettering"><b>'+esc(r.options.x.package)+'</b><span>'+esc(r.title)+'</span><small>'+esc(r.publisher)+' · '+modes[how(r.options.x)]+'</small></div>';
 return '<div class="lettering"><b>'+esc(r.alias.split(' ').find(x=>/^[a-zA-Z]+$/.test(x))||r.key.toUpperCase())+'</b><span>'+esc(r.title)+'</span><small>学位论文 · 来源索引</small></div>';
}
function button(group,key,label,on,cl=''){
 return '<button class="'+cl+(on?' on':'')+'" data-'+group+'="'+key+'" aria-pressed="'+on+'">'+label+'</button>';
}
function render(){
 const journal=isJournalView(),dedicated=tab==='journals';
 $('galleryFooter').textContent=journal?'多本期刊可能共用同一版式。投稿前请核对期刊最新作者指南、匿名要求及参考文献格式。':
  (tab==='schools'||kind==='school')?'高校起步工程基于对应 LaTeX 文档类编写。提交前请核对院系当年的格式要求及模板许可。':
  '使用前请核对模板版本、格式要求及使用许可。';
 const base=candidates(),list=entries(base);
 const query=$('q').value.trim();
 const isHome=tab==='all'&&kind==='all'&&mode==='all'&&!query&&degree==='all';
 $('categories').hidden=!isHome;
 $('sectionName').textContent=dedicated?'期刊投稿模板':tab==='schools'?'高校索引':tab==='saved'?'我的收藏':'LaTeX 模板';
 $('intro').textContent=dedicated?'按刊名、学科或出版社查找投稿版式，支持期刊缩写和 LaTeX 文档类。':
  tab==='schools'?'查找 '+schools.length+' 所高校的论文模板，按学位查看排版和使用说明。':
  tab==='saved'?'在这里查看你在本机收藏的模板。':
  '查找 '+schools.length+' 所高校的论文模板、'+journals.length+' 项期刊投稿资源，以及教学和竞赛模板。';
 $('q').placeholder=dedicated?'搜索刊名、缩写或文档类，如 TVCG':tab==='schools'?'搜索高校、简称或学位，如「北大 硕士」':tab==='saved'?'搜索已收藏的模板':'搜索高校、期刊或模板';
 $('journalFilters').hidden=!journal;
 $('shortcuts').hidden=!dedicated;
 $('sort').querySelector('[value="city"]').hidden=journal;
 for(const btn of $('shortcuts').querySelectorAll('button'))btn.classList.toggle('on',btn.dataset.query===$('q').value);
 if($('sort').value==='name'||tab==='schools'&&$('sort').value==='default')list.sort(byName);
 if($('sort').value==='city')list.sort((a,b)=>a.r.city.localeCompare(b.r.city,'zh-CN')||byName(a,b));
 document.querySelectorAll('nav button').forEach(b=>{b.classList.toggle('on',b.dataset.tab===tab);b.setAttribute('aria-pressed',b.dataset.tab===tab)});
 $('savedCount').textContent=saved.size?' · '+saved.size:'';
 $('kinds').hidden=tab==='schools'||dedicated;
 $('kinds').replaceChildren(...Object.entries(kinds).map(([k,name])=>new Option(name+' ('+entries(base,k).length+')',k,false,k===kind)));
 $('modes').innerHTML=Object.entries(modes).map(([k,name])=>button('mode',k,(k==='all'?'全部':name)+'<span>'+entries(base,kind,k).length+'</span>',mode===k)).join('<span class="separator" aria-hidden="true">/</span>');
 $('levels').innerHTML=Object.entries({all:'全部学位',b:'本科',m:'硕士',d:'博士'}).map(([k,n])=>button('level',k,n+(k==='all'?'':'生'),degree===k)).join('');
 $('levels').hidden=!['all','school'].includes(kind);
 $('title').textContent=tab==='schools'?'高校索引':dedicated?($('q').value.trim()?'期刊搜索结果':'期刊模板'):tab==='saved'?'我的收藏':$('q').value.trim()?'搜索结果':kinds[kind];
 $('count').textContent=list.length+((tab==='schools'||kind==='school')?' 所高校':' 项');
 $('reset').hidden=(kind==='all'||dedicated)&&mode==='all'&&degree==='all'&&!$('q').value&&!Object.keys(journalFilters).some(id=>$(id).value);
 $('cards').className=tab==='schools'?'schoollist':'cards';
 const last=Math.ceil(list.length/size);
 page=Math.max(1,Math.min(last,page));
 $('cards').innerHTML=list.slice((page-1)*size,page*size).map(card).join('');
 $('empty').hidden=list.length>0;
 const blank=tab==='saved'&&!saved.size;
 $('empty').querySelector('h3').textContent=blank?'还没有收藏模板':'没有找到匹配的模板';
 $('empty').querySelector('p').textContent=blank?'点击卡片上的书签，下次就能在这里找到它。':journal?'试试期刊全名或缩写，或清除当前筛选。':'试试学校全名、英文缩写，或清除当前筛选。';
 $('pager').innerHTML=last<2?'':(page>1?button('page',page-1,'上一页',false):'')+Array.from({length:last},(_,i)=>button('page',i+1,i+1,page===i+1)).join('')+(page<last?button('page',page+1,'下一页',false):'');
}
function reset(which=tab){
 if(busy)return;
 closeDetail();
 window.scrollTo(0,0);
 tab=which;degree=mode='all';kind=which==='journals'?'journal':'all';clearJournalFilters();page=1;$('q').value='';$('sort').value='default';render();
}
function toggle(key){
 if(saved.has(key))saved.delete(key);else saved.add(key);
 try{localStorage.setItem(storageKey,JSON.stringify([...saved]))}catch{memory=true}
 render();
 if(memory)toast('当前环境只能在本次打开期间保留收藏。');
}
// Keep the search, filters and scroll position intact while viewing a template.
let previousScroll=0, returnControl;
function closeDetail(){
 if(!$('detail').open)return;
 $('detail').close();
 $('browse').hidden=$('galleryFooter').hidden=false;
 $('server').hidden=!canCreate;
 window.scrollTo(0,previousScroll);
 if(returnControl?.isConnected)returnControl.focus({preventScroll:true});
 else $('title').focus({preventScroll:true});
}
function show(key,l){
 const opening=!$('detail').open;
 if(opening){
  previousScroll=window.scrollY;
  returnControl=document.activeElement;
 }
 selected=rows.get(key);active=l;
 const r=selected,o=r.options[l],uni=r.kind==='school',journal=r.kind==='journal';
 const isLocal=!!o.id;
 const levelTabs=Object.keys(r.options).map(k=>button('choose',k,names[k],k===l)).join('');
 const download=isLocal?'<button data-action="export" class="'+(canCreate?'outline':'green')+'">'+icon('down')+'下载 ZIP</button>':
  o.download?archiveLink(o.download,'下载发布包'):'';
 const source=(r.classRepo?archiveLink(r.classRepo,'文档类上游'):'')+
  (o.source?archiveLink(o.source,o.revision?'查看原模板':isLocal?'文档类说明':o.source.includes('www.overleaf.com/')?'在 Overleaf 查看':'查看项目来源'):'')+
  (o.guide?archiveLink(o.guide,'投稿指南'):'');
 const related=journal&&r.venues.length?'<details class="venues"'+(r.venues.length<=3||$('q').value?' open':'')+'><summary>相关刊名与检索词</summary><ul>'+
  r.venues.map(v=>'<li>'+esc(v)+'</li>').join('')+'</ul></details>':'';
 const hint=o.files?'首次新建或下载时从 GitHub 获取所选工程，校验后缓存在当前设备。预览可离线查看。':journal?(isLocal?'本地工程是排版示例。':'需从外部来源获取，未在本机编译。')+'投稿前请按目标期刊的最新指南核对版式、匿名要求和参考文献格式。':
  !uni?'使用时请保留源文件的目录结构。':
  o.revision?'工程已包含文档类。请按院系当年的要求核对字体、封面和附件。':
  isLocal?'示例依赖 TeX Live 中的文档类。请按院系要求核对声明、字体和附件。':
  o.download?'下载由维护者提供的版本，未在本机试编译。请按说明选择学位并核对最新规范。':'请在来源页面查看对应学位的说明，核对模板版本和使用许可。';
 const fields=[
  [journal?'出版社':'类型',journal?(o.noUpstream?'':r.publisher):uni?names[l]+(l==='b'?'毕业论文':'学位论文'):kinds[r.kind]],
  ...(uni?[['所在城市',r.city]]:[]),
  ...(journal?[['版式',r.layout],['学科',r.subjects.join('、')]]:[]),
  ...(o.noUpstream?[
   ['编写方',journal?r.publisher:o.package],
   ['模板来源','独立编写，无上游模板。'+(o.source?'“文档类说明”仅介绍排版所用的 '+o.package+' 文档类。':'')]
  ]:[[uni&&isLocal?'文档类':'模板',o.package]]),
  ...(r.classRepo?[['工程来源','Ayaka Leaf 基于 '+o.package+' 文档类独立编写的示例，未获校方认证。']]:[]),
  ...(o.files?[['模板来源','BluesilveEmperor / LaTeX-Templates-Collected'],['收录版本',o.revision.slice(0,7)]]:[]),
  ...(isLocal?[['编译器',engine(o)],['主文件','main.tex']]:[]),
  ['说明',o.note]
 ];
 const facts=fields.filter(([,value])=>value).map(([name,value])=>'<dt>'+name+'</dt><dd>'+esc(value)+'</dd>').join('');
 const project=canCreate&&isLocal?'<label>项目名称<input id="project" maxlength="100" value="'+esc(r.title+(uni?names[l]+'论文':''))+'"></label>':'';
 const create=canCreate&&isLocal?'<button class="green" data-action="create">用此模板新建</button>':'';
 const preview=isLocal?'<button data-action="zoom" aria-label="切换预览大小" aria-pressed="false"><img src="'+media(o.id)+'" alt="'+esc(r.title)+'首页预览"></button>':lettering(r);
 $('detail').classList.remove('zoom');
 $('detail').innerHTML='<div class="backline"><button data-action="close" class="link">'+icon('arrow')+'返回模板列表</button>'+
  '<button class="saveLink" data-save="'+key+'" aria-pressed="'+saved.has(key)+'">'+icon('book')+(saved.has(key)?'已收藏':'收藏')+'</button></div>'+
  '<div class="detail" '+colors(r)+'><div class="data"><h2 tabindex="-1" id="name">'+esc(r.title)+'</h2>'+
  '<div class="byline">'+kinds[r.kind]+'<span class="tag '+how(o)+'">'+modes[how(o)]+'</span>'+originTag(r,o)+'</div>'+
  (uni?'<div class="dlevel" role="group" aria-label="可选学位">'+levelTabs+'</div>':'')+project+
  '<div class="actions">'+create+download+source+'</div><div id="result" role="status"></div>'+
  '<dl>'+facts+'</dl>'+related+'<p class="foot">'+hint+'</p></div><div class="sheet">'+preview+'</div></div>';
 if(opening){
  $('browse').hidden=$('galleryFooter').hidden=true;
  $('server').hidden=!hosted;
  $('detail').show();
  $('name').focus({preventScroll:true});
  window.scrollTo(0,0);
 }else $('detail').querySelector('[data-choose="'+l+'"]')?.focus({preventScroll:true});
}
let timer;
function toast(msg){
 clearTimeout(timer);$('notice').textContent=msg;$('notice').hidden=false;
 timer=setTimeout(()=>$('notice').hidden=true,4500);
}
function send(action,id,projectName){
 if(!native||busy)return;
 busy=true;
 if($('detail').open){
  $('result').textContent=selected.options[active].files?'正在获取并校验模板…':action==='create'?'正在创建项目…':'正在导出…';
  $('detail').querySelectorAll('button').forEach(b=>b.disabled=true);
 }else $('server').disabled=true;
 native.postMessage({action,id,projectName});
}
// 只使用当前站点的浏览器会话。与工作台相同，先上传工程，再设置编译器。
async function createInBrowser(option){
 const field=$('project'), result=$('result');
 const name=field.value.trim();
 if(!name){result.textContent='请填写项目名称。';field.focus();return}
 busy=true;
 const controls=$('detail').querySelectorAll('button:not(:disabled),input:not(:disabled)');
 controls.forEach(el=>el.disabled=true);
 result.textContent='正在创建项目…';
 let uploading=false, url='';
 try{
  const settings=await fetch('/user/settings',{cache:'no-store',credentials:'same-origin',signal:AbortSignal.timeout(15000)});
  const page=new DOMParser().parseFromString(await settings.text(),'text/html');
  const token=page.querySelector('meta[name="ol-csrfToken"]')?.content;
  if(!settings.ok||!token||new URL(settings.url).pathname.startsWith('/login')){
   result.textContent='请先在“我的项目”中登录，再回来新建。';
   return;
  }
  if(option.files)result.textContent='正在获取并校验模板…';
  const archive=option.files?new Response(await collectProject(option)):
   await fetch('packages/'+option.id+'.zip',{redirect:'error',signal:AbortSignal.timeout(30000)});
  if(!archive.ok || archive.headers.get('content-type')?.includes('text/html')){
   result.textContent='模板包暂时不可用，请刷新画廊后重试。';
   return;
  }
  const body=new FormData();
  body.append('name',name+'.zip');
  body.append('qqfile',await archive.blob(),'template.zip');
  const headers={'X-CSRF-TOKEN':token,'Accept':'application/json'};
  uploading=true;
  const created=await fetch('/project/new/upload',{method:'POST',headers,body,redirect:'error',
   credentials:'same-origin',signal:AbortSignal.timeout(90000)});
  if(!created.ok&&created.status<500){
   result.textContent=created.status===403||created.status===401?'登录已过期，请重新登录。':'创建失败（HTTP '+created.status+'），请检查项目名称和站点设置。';
   return;
  }
  const id=(await created.json()).project_id;
  if(!created.ok||typeof id!=='string'||!/^[a-f0-9]{24}$/i.test(id))throw new Error('project_id');
  url='/project/'+id;
  const configured=await fetch(url+'/settings',{method:'POST',redirect:'error',credentials:'same-origin',
   headers:{...headers,'Content-Type':'application/json'},signal:AbortSignal.timeout(15000),
   body:JSON.stringify({compiler:option.engine==='pdflatex'?'pdflatex':'xelatex'})});
  if(!configured.ok)throw new Error('compiler');
  result.textContent='项目已创建，正在打开…';
  location.assign(url);
 }catch(err){
  if(err instanceof TemplateError){result.textContent=err.message;return}
  if(url){
   const link=document.createElement('a');
   link.href=url;link.textContent='打开项目';
   result.replaceChildren('项目已创建，请在项目设置中选择 '+engine(option)+'。',link);
  }else result.textContent=uploading?'创建结果暂时无法确认，请先到“我的项目”查看，避免重复创建。':'无法连接本站，请确认服务运行正常。';
 }finally{
  busy=false;
  controls.forEach(el=>el.disabled=false);
  if(url)$('detail').querySelector('[data-action="create"]').disabled=true;
 }
}
class TemplateError extends Error {}
// 浏览器按散列缓存原文件，读取缓存也重新校验。禁止存储时仍可下载。
async function collectProject(option){
 if(!globalThis.crypto?.subtle)throw new TemplateError('校验模板需要安全连接，请使用启动器画廊、localhost 或 HTTPS。');
 let cache;
 try{cache=await caches.open('ayaka.template.sources.v1')}catch{}
 const zip=new JSZip();
 const queue=Object.entries(option.files);
 const controller=new AbortController();
 const timer=setTimeout(()=>controller.abort(),60000);
 async function next(){
  while(queue.length){
   const [name,file]=queue.shift();
   const url='https://raw.githubusercontent.com/BluesilveEmperor/LaTeX-Templates-Collected/'+option.revision+'/'+file.path.split('/').map(encodeURIComponent).join('/');
   async function valid(bytes){
    if(!bytes||bytes.byteLength!==file.size)return false;
    const digest=await crypto.subtle.digest('SHA-256',bytes);
    return Array.from(new Uint8Array(digest),x=>x.toString(16).padStart(2,'0')).join('')===file.sha256;
   }
   let bytes;
   if(cache)try{bytes=await (await cache.match(url))?.arrayBuffer()}catch{}
   if(!await valid(bytes)){
    const response=await fetch(url,{signal:controller.signal,credentials:'omit',referrerPolicy:'no-referrer',redirect:'error',cache:'no-store'});
    if(!response.ok)throw new TemplateError('模板下载失败（HTTP '+response.status+'），请检查仓库版本后重试。');
    const reader=response.body.getReader();
    bytes=new ArrayBuffer(file.size);
    let offset=0;
    while(true){
     const {done,value}=await reader.read();
     if(done)break;
     if(value.length+offset>file.size)throw new TemplateError('模板文件超出预期大小。');
     new Uint8Array(bytes).set(value,offset);
     offset+=value.length;
    }
    if(offset!==file.size||!await valid(bytes))throw new TemplateError('模板文件校验失败，请重试。');
    if(cache)try{await cache.put(url,new Response(bytes))}catch{}
   }
   if(file.replace){
    let text=new TextDecoder('utf-8',{ignoreBOM:true}).decode(bytes);
    for(const [from,to] of file.replace)text=text.replaceAll(from,to);
    bytes=new TextEncoder().encode(text);
   }
   zip.file(name,bytes);
  }
 }
 try{
  await Promise.all(Array.from({length:4},next));
  return await zip.generateAsync({type:'blob'});
 }catch(err){
  if(err instanceof TemplateError)throw err;
  throw new TemplateError('获取模板失败，请检查 GitHub 连接后重试。');
 }finally{clearTimeout(timer);controller.abort()}
}
async function action(a){
 if(busy)return;
 if(a==='close')return closeDetail();
 if(a==='zoom'){
  const zoom=$('detail').classList.toggle('zoom');
  $('detail').querySelector('[data-action="zoom"]').setAttribute('aria-pressed',zoom);
  $('detail').scrollIntoView({block:'start'});
  return;
 }
 const id=selected.options[active].id;
 if(native)return send(a,id,$('project')?.value.trim());
 if(hosted&&a==='create'&&id)return createInBrowser(selected.options[active]);
 if(a==='export'&&id){
  const link=document.createElement('a');
  const option=selected.options[active];
  if(option.files){
   busy=true;
   const controls=$('detail').querySelectorAll('button:not(:disabled),input:not(:disabled)');
   controls.forEach(el=>el.disabled=true);
   $('result').textContent='正在获取并校验模板…';
   try{link.href=URL.createObjectURL(await collectProject(option))}
   catch(err){$('result').textContent=err.message;return}
   finally{busy=false;controls.forEach(el=>el.disabled=false)}
   setTimeout(()=>URL.revokeObjectURL(link.href),60000);
  }else link.href=hosted?'packages/'+id+'.zip':'data:application/zip;base64,'+localAssets[id][1];
  link.download=selected.title.replace(/[\\/:*?"<>|]/g,'-')+(active==='x'?'':'-'+names[active])+'.zip';
  document.body.append(link);link.click();link.remove();
  $('result').textContent='将 ZIP 上传到工作台，选择 main.tex 和 '+engine(selected.options[active])+'。';
 }
}
function jumpToResults(){
 $('title').focus({preventScroll:true});
 $('results').scrollIntoView({block:'start'});
}
function chooseKind(next){
 if(next==='journal'&&tab==='all'){tab='journals';$('sort').value='default'}
 clearJournalFilters();
 kind=next;
 if(!['school','all'].includes(kind))degree='all';
 page=1;render();
}
$('kinds').onchange=()=>{chooseKind($('kinds').value);jumpToResults()};
$('viewAll').onclick=jumpToResults;
document.addEventListener('click',e=>{
 const b=e.target.closest('button');if(!b||busy)return;
 const d=b.dataset;
 if(d.tab)return reset(d.tab);
 if(d.query){
  $('q').value=$('q').value===d.query?'':d.query;
  mode='all';clearJournalFilters();page=1;render();return;
 }
 if(d.open)return show(d.open,d.level);
 if(d.choose)return show(selected.key,d.choose);
 if(d.save){
  toggle(d.save);
  if($('detail').open){
   b.setAttribute('aria-pressed',saved.has(d.save));
   b.innerHTML=icon('book')+(saved.has(d.save)?'已收藏':'收藏');
  }else document.querySelector('#cards [data-save="'+d.save+'"]')?.focus({preventScroll:true});
  return;
 }
 if(d.action)return action(d.action);
 if(d.page){page=Number(d.page);render();jumpToResults();return}
 if(d.kind){
  chooseKind(d.kind);
  if(d.kind==='all')jumpToResults();
  else window.scrollTo(0,0);
  return;
 }
 if(d.level)degree=d.level;
 else if(d.mode)mode=d.mode;
 else return;
 const fromResults=b.closest('#results');
 page=1;render();
 if(fromResults)jumpToResults();
});
$('q').oninput=()=>{page=1;render()};
$('find').onsubmit=e=>{e.preventDefault();page=1;render();jumpToResults()};
$('home').onclick=$('recover').onclick=()=>reset('all');
$('reset').onclick=()=>reset();
$('sort').onchange=()=>{page=1;render()};
$('help').onclick=()=>$('instructions').showModal();
$('exitHelp').onclick=()=>$('instructions').close();
document.addEventListener('keydown',e=>{
 if(!busy&&e.key==='Escape'&&$('detail').open&&!$('instructions').open){
  e.preventDefault();
  action($('detail').classList.contains('zoom')?'zoom':'close');
  return;
 }
 if(e.key==='/'&&!e.ctrlKey&&!e.altKey&&!document.querySelector('dialog[open]')&&document.activeElement!==$('q')){e.preventDefault();$('q').focus()}
});
if(hosted){
 $('server').hidden=false;
 $('server').textContent='我的项目';
 $('server').onclick=()=>window.open('/project','_blank','noopener');
}
if(native){
 $('server').hidden=false;
 $('server').onclick=()=>{if(!$('detail').open)send('server')};
 native.addEventListener('message',e=>{
  busy=false;$('server').disabled=false;
  if($('detail').open){
   $('detail').querySelectorAll('button').forEach(b=>b.disabled=false);
   $('result').textContent=e.data.message;
  }else toast(e.data.message);
 });
}

render();
