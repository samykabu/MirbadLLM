'use strict';
const one = (selector, root = document) => root.querySelector(selector);
const all = (selector, root = document) => [...root.querySelectorAll(selector)];
const here = document.body.dataset.page;
const params = new URLSearchParams(location.search);
const toast = one('.toast');
let toastTimer;
function announce(message) {
  toast.textContent = message;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { toast.textContent = ''; }, 4200);
}
function setTheme(theme) {
  document.documentElement.dataset.bsTheme = theme;
  const next = theme === 'dark' ? 'light' : 'dark';
  one('.theme span').textContent = next === 'dark' ? 'Dark' : 'Light';
  one('.theme').setAttribute('aria-label', 'Switch to ' + next + ' theme');
  one('.theme').setAttribute('aria-pressed', String(theme === 'dark'));
  try { localStorage.setItem('mirbad-workbench-theme', theme); } catch {}
  window.name = 'mirbad-workbench-' + theme;
}
let theme = window.name === 'mirbad-workbench-dark' ? 'dark' : 'light';
try { theme = localStorage.getItem('mirbad-workbench-theme') || theme; } catch {}
setTheme(theme);
one('.theme').onclick = () => setTheme(document.documentElement.dataset.bsTheme === 'light' ? 'dark' : 'light');
function setMenu(open) {
  document.body.classList.toggle('menu-open', open);
  one('.menu-scrim').hidden = !open;
  one('.mobile-menu').setAttribute('aria-expanded', String(open));
  if (open) one('.rail a').focus();
}
one('.mobile-menu').onclick = () => setMenu(!document.body.classList.contains('menu-open'));
one('.menu-scrim').onclick = () => setMenu(false);
all('select[data-jump]').forEach(s => s.onchange = () => { if (s.value) location.href = s.value; });
const search = one('.searchbox input');
if (search) search.oninput = () => {
  const rows = all('.objects .object');
  rows.forEach(el => el.hidden = !el.textContent.toLowerCase().includes(search.value.trim().toLowerCase()));
  one('.no-match').hidden = rows.some(el => !el.hidden);
};
function state(value) {
  const control = one('.state-switch');
  if (!control) return;
  control.value = value;
  one('.loaded-content').hidden = value !== 'loaded';
  one('.sample-states').hidden = value === 'loaded';
  all('[data-state-pane]').forEach(s => s.hidden = s.dataset.statePane !== value);
}
if (one('.state-switch')) one('.state-switch').onchange = e => state(e.target.value);
all('[data-reset-state]').forEach(b => b.onclick = () => state('loaded'));
const tours = [
 ['Choose a workspace','The rail groups fleet objects, models, benchmarks, access and system settings.'],
 ['Find a node','The object list keeps node identity visible while you inspect its details.'],
 ['Check memory headroom','The Overview separates GPU use, host memory and capacity reserved for other work.'],
 ['Read service levels','Compare recent latency, failures and request volume within the same time window.'],
 ['Run a model','The lifecycle controls show placement and serving impact before a start or stop.'],
 ['Add a model','Choose a compatible runtime, checkpoint and memory budget, then review the definition.'],
 ['Grow the fleet','Create a join command and verify the presented agent fingerprint.'],
 ['Connect a client','Select a served name and copy the client configuration with its required key scope.'],
 ['Return to your work','Use the persistent attention link to inspect a failed job or resume an object from the rail.']
];
let tourIndex = 0;
function showTour(i) {
  tourIndex = Math.max(0, Math.min(tours.length - 1, i));
  one('#tour-position').textContent = (tourIndex + 1) + ' of ' + tours.length;
  one('#tour-title').textContent = tours[tourIndex][0];
  one('#tour-detail').textContent = tours[tourIndex][1];
  one('[data-tour="-1"]').disabled = !tourIndex;
  one('[data-tour="1"]').textContent = tourIndex === tours.length - 1 ? 'Finish' : 'Next';
}
all('[data-tour]').forEach(b => b.onclick = () => {
  if (b.dataset.tour === '1' && tourIndex === tours.length - 1) one('#tour').close();
  else showTour(tourIndex + Number(b.dataset.tour));
});
function verifyDialog(dialog) {
  const ok = one('[data-confirm]', dialog);
  if (!ok) return;
  const input = all('input:not([type=checkbox])', dialog).at(-1);
  ok.disabled = Boolean(ok.hasAttribute('data-required-check') && !one('input:checked', dialog))
    || Boolean(ok.dataset.typed && input?.value !== ok.dataset.typed);
}
function openDialog(id) {
  const dialog = document.getElementById(id);
  if (!dialog || dialog.open) return;
  if (id === 'tour') showTour(0);
  verifyDialog(dialog);
  dialog.showModal();
}
all('dialog').forEach(d => {
  d.addEventListener('input', () => verifyDialog(d));
  d.addEventListener('click', e => { if (e.target === d && !e.target.closest('.drawer')) d.close(); });
});
const field = (root, label) => all('label.field', root).find(l => l.firstChild?.textContent.trim() === label)?.querySelector('input,select,textarea');
function downloadSample(name, content, mime) {
  const url = URL.createObjectURL(new Blob([content], {type:mime}));
  const a = document.createElement('a'); a.href = url; a.download = name; a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
function publicSnapshot(root){
  const data={family:field(root,'Catalog family override')?.value||'Example',deployment:'example-8b',hardware:'node-a / GPU 0',context:4096,prompt:'Extract total and currency from invoice.txt.',timing:{firstTokenSeconds:0.42,decodeTokensPerSecond:42}};
  const extras={'Include protocol and contention evidence':['protocol','3 repetitions; no competing work observed'],'Include prefill sweep':['prefill',{coldSeconds:1.22,repeatSeconds:0.31}],'Include coverage':['coverage','2 of 3 trials'],'Include full response':['response',{total:42,currency:'USD'}],'Include downloadable files':['files',['response.json']],'Include selected input · invoice.txt':['inputs',[{name:'invoice.txt',content:'Total due: USD 42.00'}]],'Include ratings and aggregates':['review',{meanAccuracy:5,reviewers:1}],'Include reviewer-approved anonymous comments':['comments',['Exact values.']],'Include field names and match results':['checks',{total:true,currency:true}]};
  for(const checkbox of all('input[type=checkbox]:checked',root)){const item=extras[checkbox.closest('label').textContent.trim()];if(item)data[item[0]]=item[1];}
  const conclusion=field(root,'Public conclusion')?.value.trim();if(conclusion)data.conclusion=conclusion;
  return data;
}
function sendChat(){
  const conversation=one('#conversation .panelbody'), input=field(conversation,'Message');
  if(!input.value.trim()){announce('Enter a message first.');input.focus();return;}
  for(const [name,message] of [['You',input.value],['Example 8B','Sample reply: the invoice total is USD 42.']]){
    const bubble=document.createElement('div'), label=document.createElement('small'), para=document.createElement('p');
    bubble.className='bubble'+(name==='You'?'':' reply');label.textContent=name;para.textContent=message;
    bubble.append(label,para);conversation.insertBefore(bubble,one('.fields',conversation));
  }
  input.value='';announce('Sample reply complete.');
}
async function action(button) {
  const label = button.textContent.trim();
  if (label.startsWith('Copy ')) {
    const values={'Copy base URL':'http://controller.example.test:8080/v1','Copy metrics URL':'http://controller.example.test:8080/metrics','Copy served name':'example-8b','Copy MCP URL':'http://controller.example.test:8080/mcp','Copy request reference':'demo-64a2'};
    const previous = button.previousElementSibling;
    const value = values[label] || (previous?.matches('pre') ? previous.textContent : button.closest('.panelbody')?.querySelector('pre')?.textContent);
    if (!value) {announce('Select the displayed sample text to copy it.');return;}
    try {await navigator.clipboard.writeText(value);announce('Copied to clipboard.');} catch {announce('Clipboard unavailable. Select and copy the displayed text.');}
    return;
  }
  if(label==='Send message'){sendChat();return;}
  if(label==='New chat'){all('.bubble').forEach(x=>x.remove());field(document,'Message').value='';}
  if(label==='Use suggested prompt')field(document,'Message').value='Summarize this invoice.';
  if(label==='Remove attachment'){const input=one('input[type=file]');if(input)input.value='';}
  if(label==='Download logs'){downloadSample('example-8b.log',one('#process-output pre').textContent,'text/plain');}
  if(label==='Download JSON'){downloadSample('sample-run.json',JSON.stringify(publicSnapshot(button.closest('.panelbody')),null,2),'application/json');}
  if(label==='Download private files'){
    const bytes=Uint8Array.from(atob('UEsDBBQAAAAAAAGdil0YxNlzFQAAABUAAAALAAAAaW52b2ljZS50eHRUb3RhbCBkdWU6IFVTRCA0Mi4wMApQSwMEFAAAAAAAAZ2KXeMLRzUeAAAAHgAAAA0AAAByZXNwb25zZS5qc29ueyJ0b3RhbCI6NDIsImN1cnJlbmN5IjoiVVNEIn0KUEsBAhQAFAAAAAAAAZ2KXRjE2XMVAAAAFQAAAAsAAAAAAAAAAAAAAIABAAAAAGludm9pY2UudHh0UEsBAhQAFAAAAAAAAZ2KXeMLRzUeAAAAHgAAAA0AAAAAAAAAAAAAAIABPgAAAHJlc3BvbnNlLmpzb25QSwUGAAAAAAIAAgB0AAAAhwAAAAAA'),c=>c.charCodeAt(0));downloadSample('sample-trial-files.zip',bytes,'application/zip');
  }
  if(label==='Discard changes')all('input,textarea,select',button.closest('section')).forEach(el=>{if(el.tagName==='SELECT')el.selectedIndex=0;else el.value=el.defaultValue;});
  announce(button.dataset.message);
}
document.addEventListener('click', e => {
  const button=e.target.closest('button'); if(!button)return;
  if(button.dataset.open){
    if(button.textContent.trim()==='Review public snapshot'){
      const preview=document.getElementById(button.dataset.open).querySelector('pre');
      if(preview)preview.textContent=JSON.stringify(publicSnapshot(button.closest('.panelbody')),null,2);
    }
    openDialog(button.dataset.open);return;
  }
  if(button.hasAttribute('data-close')){button.closest('dialog').close();return;}
  if(button.dataset.confirm){
    button.closest('dialog').close();announce(button.dataset.confirm+' · sample action complete.');
    if(button.dataset.next) location.href=button.dataset.next;
    return;
  }
  if(button.dataset.message){action(button);return;}
  if(button.matches('.sort')){
    const th=button.closest('th'),t=th.closest('table'),col=th.cellIndex;
    const ascending=th.getAttribute('aria-sort')!=='ascending';
    all('th',t).forEach(x=>x.removeAttribute('aria-sort'));th.setAttribute('aria-sort',ascending?'ascending':'descending');
    const collator=new Intl.Collator(undefined,{numeric:true,sensitivity:'base'});
    const rows=all('tbody tr',t).sort((a,b)=>collator.compare(a.cells[col].textContent.trim(),b.cells[col].textContent.trim())*(ascending?1:-1));
    t.tBodies[0].append(...rows);
  }
});
function showRuntime(name){
  const ids=['vllm','llama-cpp','mlx','sglang','nim','tensorfold','basalt'];
  const key=name.toLowerCase().replace(/[^a-z0-9]+/g,'-');
  ids.forEach(id=>{const el=document.getElementById(id);if(el)el.hidden=id!==key;});
  const select=field(document,'Runtime preview');if(select)select.value=Array.from(select.options).find(o=>o.value.toLowerCase().replace(/[^a-z0-9]+/g,'-')===key)?.value||'vLLM';
  document.dispatchEvent(new Event('runtime-preview-changed'));
}
const rt=field(document,'Runtime preview');
if(rt){showRuntime(rt.value);rt.onchange=()=>{showRuntime(rt.value);one('#'+rt.value.toLowerCase().replace(/[^a-z0-9]+/g,'-')).scrollIntoView();};}
const checkpoint=one('#checkpoint');
if(checkpoint&&rt){
  const source=field(checkpoint,'Checkpoint source'),controls=all('button',checkpoint);
  const remoteFields=['Repository','Revision','Saved access token','Allow patterns'];
  const detail=document.createElement('p');detail.className='checkpoint-status';detail.setAttribute('role','status');
  one('.panelbody',checkpoint).append(detail);
  let phase='failed';
  function updateCheckpoint(){
    const remote=source.selectedIndex===1,gguf=rt.value==='llama.cpp';
    for(const name of remoteFields)field(checkpoint,name).closest('label').hidden=!remote;
    field(checkpoint,'GGUF metadata file').closest('label').hidden=!gguf;
    for(const button of controls){
      const label=button.textContent.trim();
      if(label==='Read GGUF header'){button.hidden=!gguf;continue;}
      if(label==='Download checkpoint')button.hidden=!remote||phase!=='idle';
      if(label==='Inspect repository')button.hidden=!remote;
      if(label==='Cancel download')button.hidden=!remote||phase!=='running';
      if(label==='Retry download'||label==='Dismiss failed download')button.hidden=!remote||phase!=='failed';
    }
    detail.textContent=remote?(phase==='failed'?'Auxiliary checkpoint download failed. The repository requires an access token. Choose a saved token and retry.':phase==='running'?'Downloading example/example-8b · 2.1 of 8 GiB.':'Ready to inspect the repository or start a download.'):(gguf?'Read the GGUF header to estimate its GPU and host memory.':'Local checkpoint selected. Weights and tokenizer are available on the target.');
  }
  source.addEventListener('change',updateCheckpoint);document.addEventListener('runtime-preview-changed',updateCheckpoint);
  checkpoint.addEventListener('click',e=>{const label=e.target.closest('button')?.textContent.trim();
    if(label==='Retry download'){phase='running';updateCheckpoint();}
    if(label==='Dismiss failed download'||label==='Cancel download'){phase='idle';updateCheckpoint();}
  });
  const download=controls.find(b=>b.textContent.trim()==='Download checkpoint');
  document.getElementById(download.dataset.open).querySelector('[data-confirm]').addEventListener('click',()=>{phase='running';updateCheckpoint();});
  function revealCheckpointTarget(){
    const target=document.getElementById(location.hash.slice(1));
    if(!target||!checkpoint.contains(target))return;
    const label=target.textContent.trim();
    if(label.startsWith('GGUF metadata file')||label==='Read GGUF header')showRuntime('llama.cpp');
    if(remoteFields.some(s=>label.startsWith(s))||/download|repository/i.test(label)){
      source.selectedIndex=1;
      if(label==='Download checkpoint')phase='idle';
      if(label==='Cancel download')phase='running';
      if(/Retry|Dismiss/.test(label))phase='failed';
    }
    updateCheckpoint();
  }
  window.addEventListener('hashchange',revealCheckpointTarget);revealCheckpointTarget();updateCheckpoint();
}
function revealAnchor(){
  let id;try{id=decodeURIComponent(location.hash.slice(1));}catch{return;}
  const el=document.getElementById(id);if(!el)return;
  const parent=el.closest('section.panel');
  if(rt && parent?.hidden)showRuntime(parent.id);
  const dialog=el.closest('dialog');if(dialog&&!dialog.open)openDialog(dialog.id);
  if(el.hidden===false && location.hash)el.scrollIntoView();
}
window.addEventListener('hashchange',revealAnchor);
if(location.hash)requestAnimationFrame(revealAnchor);
if(here==='chat'){const input=field(document,'Message');input.addEventListener('keydown',e=>{if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();sendChat();}});}
function filterTable(section,labels){
  const root=document.getElementById(section);if(!root)return;
  const inputs=labels.map(s=>field(root,s)).filter(Boolean), rows=all('tbody tr',root);
  const filter=()=>rows.forEach(row=>{row.hidden=inputs.some(input=>{
    const value=input.value.toLowerCase();return value&&!value.startsWith('all')&&!row.textContent.toLowerCase().includes(value);
  });});
  inputs.forEach(i=>i.addEventListener('input',filter));
}
if(here==='models')filterTable('registry',['Find model','Node']);
if(here==='services')filterTable('managed-services',['Filter services']);
if(here==='releases')filterTable('release-history',['Category']);
if(here==='connect'){const model=field(document,'Model in snippets');all('#client-settings pre').forEach(pre=>pre.dataset.original=pre.textContent);model.onchange=()=>all('#client-settings pre').forEach(pre=>pre.textContent=pre.dataset.original.replaceAll('example-8b',model.value));}
let goKey = false;
const destinations={d:'dashboard',m:'models',n:'nodes',c:'chat',k:'connect',s:'services',b:'backup'};
document.addEventListener('keydown',e=>{
  if(e.key==='Escape'){setMenu(false);return;}
  if(e.ctrlKey||e.metaKey||e.altKey||e.target.closest('textarea,input,select,dialog')||here==='login')return;
  if(goKey){goKey=false;if(destinations[e.key])location.href=destinations[e.key]+'.html';return;}
  if(e.key==='g'){goKey=true;setTimeout(()=>goKey=false,1200);}
  if(e.key==='?')openDialog('shortcuts');
  if(e.key==='/' && search){e.preventDefault();search.focus();}
  if(e.key==='a')location.href='new-model.html';
  if(e.key==='n')location.href='chat.html';
  if(['b','t'].includes(e.key)&&['model-overview','model-editor','model-benchmark','model-tune','logs'].includes(here))location.href=(e.key==='b'?'model-benchmark':'model-tune')+'.html?confirm=1';
});
if(params.has('confirm')){const trigger=one('.toolstrip [data-open]');if(trigger)openDialog(trigger.dataset.open);}

function selectSample(){
  const nodeKey=params.get('node'), modelKey=params.get('model');
  const nodeDetail=here==='node-detail'||here==='services';
  const nodeProfiles={b:{node:'node-b',model:'Vector 1B',runtime:'llama.cpp',free:36,total:48,used:12,load:46,os:'Linux',kind:'discrete GPU',budget:12},c:{node:'node-c',model:'Draft 3B',runtime:'MLX',free:24,total:32,used:8,load:0,os:'macOS',kind:'unified memory',budget:8}};
  const profile=nodeProfiles[nodeDetail?nodeKey:({vector:'b',draft:'c'})[modelKey]];
  if(!profile)return;
  const mapping=[['Linux · discrete GPU',profile.os+' · '+profile.kind],['node-a',profile.node],['example-8b',profile.model.toLowerCase().replace(' ','-')],['Example 8B',profile.model],['vLLM',profile.runtime],['14 GiB',profile.budget+' GiB'],['10 GiB',profile.free+' GiB'],['24 GiB installed',profile.total+' GiB installed'],['62%',profile.load+'%']];
  const roots=all('.detail,main>dialog,.toolstrip');
  for(const root of roots){
    const walk=document.createTreeWalker(root,NodeFilter.SHOW_TEXT);
    while(walk.nextNode()){
      const t=walk.currentNode;
      if(t.parentElement.closest('option,h2,.sectionlist,.field'))continue;
      for(const [old,replacement] of mapping)t.textContent=t.textContent.replaceAll(old,replacement);
    }
    all('input',root).forEach(input=>{for(const [old,replacement] of mapping)input.value=input.value.replaceAll(old,replacement);});
    all('[data-typed]',root).forEach(button=>{
      const original=button.dataset.typed;
      const change=mapping.find(([old])=>old===original);if(!change)return;
      button.dataset.typed=change[1];
      const label=all('label.field',button.closest('dialog')).at(-1);
      if(label){label.firstChild.textContent=label.firstChild.textContent.replace(original,change[1]);one('input',label).setAttribute('aria-label',label.firstChild.textContent);}
    });
  }
  if(here==='node-detail'){
    const row=one('#gpus tbody tr');
    if(row){row.cells[1].textContent=profile.total+' GiB';row.cells[2].textContent=profile.used+' GiB';row.cells[3].textContent='2 GiB';row.cells[4].textContent=profile.free+' GiB';}
    const usage=one('#overview meter');if(usage){usage.max=profile.total;usage.value=profile.used;one('#overview .bar b').textContent=profile.used+' / '+profile.total+' GiB';}
  }
  if(here==='model-overview'&&modelKey==='draft'){
    const stateCell=one('.stats>div');stateCell.querySelector('b').textContent='Stopped';stateCell.querySelector('span').textContent='Ready to start';
    one('.stats>div:nth-child(2) b').textContent='—';one('.stats>div:nth-child(2) span').textContent='No active generation';
    one('.stats>div:nth-child(3) b').textContent='0 / 0';
  }
  all('.objects .object').forEach(a=>a.classList.toggle('active',new URL(a.href).search===location.search));
  const mobile=one('.compact-index select');if(mobile){const option=[...mobile.options].find(o=>new URL(o.value,location.href).search===location.search);if(option)mobile.value=option.value;}
  all('.detail a,.toolstrip a').forEach(a=>{
    const u=new URL(a.href);if(!u.pathname.endsWith('.html'))return;
    const related=u.pathname.split('/').at(-1).replace('.html','');
    if(['model-overview','model-editor','logs','model-benchmark','model-tune','chat'].includes(related))u.searchParams.set('model',profile.node==='node-b'?'vector':'draft');
    if(['node-detail','services'].includes(related))u.searchParams.set('node',profile.node.slice(-1));
    a.href=u.href;
  });
}
selectSample();
// Selecting another deployment keeps the current task and swaps the object.
if(['model-editor','model-benchmark','model-tune','logs','chat'].includes(here)){
  const links=all('.objects .object');
  const options=all('.compact-index select:first-of-type option',one('.compact-index label')||document.createElement('div'));
  links.forEach((link,index)=>{
    const object=['example-8b','vector','draft'][index];
    const next=here+'.html'+(index?'?model='+object:'');
    link.href=next;
    const selected=(params.get('model')||'example-8b')===object;
    link.classList.toggle('active',selected);
    if(options[index]){options[index].value=next;options[index].selected=selected;}
  });
  if(here==='model-editor'&&params.get('model')==='vector')showRuntime('llama.cpp');
  if(here==='model-editor'&&params.get('model')==='draft')showRuntime('MLX');
}
if(here==='node-detail'&&params.get('node')==='c'){
  const models=one('.stats>div:nth-child(2)');one('b',models).textContent='0';one('span',models).textContent='1 placed · stopped';
  const memory=one('#gpus .panelbody>p');if(memory)memory.textContent='Unified memory is shared with the CPU. GPU and host totals must not be added.';
}

// Scope changes retain the selected object in a shareable local URL.
if(here==='dashboard'||here==='monitoring'){
  const nodes={'node-a':['24 GiB','10 GiB','Example 8B','42 tok/s'],'node-b':['48 GiB','36 GiB','Vector 1B','186 in/s'],'node-c':['32 GiB','24 GiB','Draft 3B','0 tok/s']};
  const n=params.get('node'),m=params.get('model'),selected=nodes[n];
  if(selected){
    one('.object-title').textContent=n;
    one('.object-meta').textContent=selected[2]+' · scoped telemetry';
    const vals=[n==='node-c'?'0 / 1':'1 / 1',selected[3],n==='node-c'?'—':'0.84 s',selected[1]];
    const details=['Selected node',selected[2],'15-minute window','Before reserve'];
    all('.stats>div').forEach((s,i)=>{one('b',s).textContent=vals[i];one('span',s).textContent=details[i];});
    all('#deployments tbody tr').forEach(tr=>tr.hidden=!tr.textContent.includes(n));
    all('#memory-headroom .bar').forEach(b=>b.hidden=!b.textContent.includes(n));
    all('.object').forEach(a=>a.classList.toggle('active',a.textContent.includes(n)));
    const picker=field(document,'Node');if(picker)picker.value=n;
    const compact=one('.compact-index select');if(compact)compact.value=here+'.html?node='+n;
  }
  if(m){const name={'example-8b':'Example 8B','vector-1b':'Vector 1B','draft-3b':'Draft 3B'}[m]||m;
    const picker=field(document,'Model');if(picker)picker.value=name;
    all('#deployments tbody tr').forEach(tr=>tr.hidden=tr.hidden||!tr.textContent.includes(name));
    one('.object-meta').textContent+=' · '+name;
  }
  for(const key of ['Node','Model']){
    const picker=field(one('#scope')||document,key);if(!picker)continue;
    picker.onchange=()=>{const url=new URL(location.href);if(picker.value.startsWith('All'))url.searchParams.delete(key.toLowerCase());else url.searchParams.set(key.toLowerCase(),picker.value);location.href=url.href;};
  }
}
if(here==='benchmark-jobs'){
  const queue=one('.toolstrip [data-open]'),impact=one('#serving-impact'),approve=one('.check input',impact);
  let reviewed=true;approve.checked=true;
  const update=()=>{queue.disabled=!reviewed||!approve.checked;queue.title=queue.disabled?'Check the current plan and allow its listed pause.':'';};
  all('#workload-and-suite input,#workload-and-suite select,#targets-and-protocol input,#targets-and-protocol select').forEach(c=>c.addEventListener('input',()=>{reviewed=false;approve.checked=false;update();announce('Plan changed. Check serving impact again.');}));
  one('[data-message]',impact).addEventListener('click',()=>{reviewed=true;update();});approve.onchange=update;update();
}
if(here==='evidence-board'||here==='evidence-running'){
  const comparison=one('#compare-results'),win=field(comparison,'Context window'),base=field(comparison,'Compare suite run'),modelNode=field(comparison,'Node'),revision=field(comparison,'Scenario revision');
  const note=document.createElement('p');note.setAttribute('role','status');comparison.querySelector('.panelbody').append(note);
  const update=()=>{
    const comparable=win.value==='4,096'&&revision.selectedIndex===0;
    all('tbody tr',comparison).forEach((tr,i)=>{tr.hidden=!comparable||(i===1&&(base.value==='This job only'||modelNode.value==='node-a'));});
    one('.scatter',comparison).hidden=!comparable||base.value==='This job only'||modelNode.value==='node-a';
    note.textContent=comparable?'':'No recorded trial matches this revision and window. Select Invoice extraction at 4,096 tokens to inspect the measured trials.';
  };
  for(const ctrl of [win,base,modelNode,revision])ctrl.onchange=update;update();
  const rep=field(document,'Repetition');if(rep)rep.onchange=()=>{const cell=all('#trial-inspector dl>div').find(d=>one('dt',d).textContent.startsWith('Elapsed'));if(cell)one('dd',cell).textContent=rep.selectedIndex?'1.42 s / 0.44 s':'1.39 s / 0.42 s';};
}
if(here==='scenario-reviews'){
  const mode=field(document,'Mode'),frame=one('#trial-frame'),size=field(document,'Preview size');
  const voteButtons=all('#private-review [data-message]'),previewButtons=all('#output-preview [data-message]');
  function reviewMode(){const blind=mode.value==='Blind comparison';voteButtons.forEach(b=>b.hidden=!blind);all('#output-preview pre')[1].hidden=!blind;one('#vote-result').textContent='';}
  mode.onchange=reviewMode;reviewMode();
  voteButtons.forEach(b=>b.addEventListener('click',()=>one('#vote-result').textContent='Preference saved. Output A · Example 8B. Output B · Draft 3B.'));
  previewButtons.forEach(b=>b.addEventListener('click',()=>frame.hidden=b.textContent!=='Play preview'));
  const resize=()=>{frame.style.width='min(100%, '+(size.selectedIndex?'1024':'390')+'px)';frame.style.height='160px';};
  size.onchange=resize;resize();
}
if(here==='backup'){
  const d=all('main dialog').find(el=>one('h2',el)?.textContent==='Download a copy');
  const a=field(d,'Passphrase'),b=field(d,'Confirm passphrase'),ok=one('[data-confirm]',d);
  d.addEventListener('input',()=>{ok.disabled=a.value!==b.value||(a.value.length>0&&a.value.length<8);});
  ok.addEventListener('click',()=>downloadSample('fleet-sample.json',JSON.stringify({example:true,models:['example-8b'],secrets:[]},null,2),'application/json'));
  all('[data-message]').find(b=>b.textContent==='Download stored snapshot')?.addEventListener('click',()=>downloadSample('stored-sample.json','{"example":true,"models":["example-8b"]}','application/json'));
}
const mobileMq=matchMedia('(max-width:800px)');
function updateRail(){
  const open=document.body.classList.contains('menu-open');
  one('.rail').inert=mobileMq.matches&&!open;one('.app').inert=mobileMq.matches&&open;
}
one('.nav-close').onclick=()=>{setMenu(false);updateRail();one('.mobile-menu').focus();};
one('.mobile-menu').addEventListener('click',()=>{updateRail();one('.rail a').focus();});
one('.menu-scrim').addEventListener('click',()=>{updateRail();one('.mobile-menu').focus();});
document.addEventListener('keydown',e=>{if(e.key==='Escape')updateRail();});
mobileMq.addEventListener('change',()=>{if(!mobileMq.matches)setMenu(false);updateRail();});
updateRail();
for(const wrapper of all('.tablewrap')){
  const headers=all('th button.sort',wrapper);if(!headers.length)continue;
  const label=document.createElement('label'),select=document.createElement('select');
  label.className='mobile-sort';label.append('Sort table',select);
  select.add(new Option('Choose order',''));
  headers.forEach((h,index)=>{const name=h.firstChild.textContent.trim();
    select.add(new Option(name+' · ascending',index+'-ascending'));
    select.add(new Option(name+' · descending',index+'-descending'));
  });
  select.onchange=()=>{if(!select.value)return;const [n,order]=select.value.split('-'),header=headers[n];
    header.closest('th').setAttribute('aria-sort',order==='ascending'?'descending':'ascending');header.click();};
  wrapper.prepend(label);
}



