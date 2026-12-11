'use strict';
{
  const root=document.getElementById('coverage');
  const get=id=>document.getElementById('cov-'+id);
  const rows=Array.from(root.querySelectorAll('tbody tr'));
  const searchTexts=rows.map(row=>row.textContent.toLowerCase());
  const url=new URL(location.href);
  let page=Math.max(1,Number(url.searchParams.get('page'))||1);
  if(['10','25','50','All'].includes(url.searchParams.get('size')))get('size').value=url.searchParams.get('size');
  function update(change){
    const term=get('search').value.toLowerCase().trim(), group=get('group').value, kind=get('kind').value;
    const size=Number(get('size').value)||rows.length;
    const matches=rows.filter((row,index)=>(group==='All'||group===row.dataset.group)&&(kind==='All'||kind===row.dataset.kind)&&searchTexts[index].includes(term));
    const last=Math.max(1,Math.ceil(matches.length/size));
    if(change==='last')page=last;
    page=Math.max(1,Math.min(last,page)); const start=(page-1)*size;
    const visible=new Set(matches.slice(start,start+size));
    rows.forEach(row=>row.hidden=!visible.has(row));
    get('count').textContent=matches.length? (start+1)+'–'+Math.min(start+size,matches.length)+' of '+matches.length+' entries':'No matching entries';
    get('page').textContent=page+' / '+last;
    get('first').disabled=get('prev').disabled=page===1;get('last').disabled=get('next').disabled=page===last;
    if(change){url.searchParams.set('page',page);url.searchParams.set('size',get('size').value);try{history.replaceState(null,'',url.href);}catch{}}
  }
  ['search','group','kind','size'].forEach(key=>get(key).addEventListener('input',()=>{page=1;update(true);}));
  get('first').onclick=()=>{page=1;update(true);};
  get('prev').onclick=()=>{page--;update(true);};
  get('next').onclick=()=>{page++;update(true);};
  get('last').onclick=()=>update('last');
  update(false);
}
