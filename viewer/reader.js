'use strict';
const $=id=>document.getElementById(id);
const article=$('article'),source=$('source'),root=document.documentElement;
let size=100;
root.classList.toggle('dark',matchMedia('(prefers-color-scheme:dark)').matches);
function theme(){
  const dark=root.classList.contains('dark');
  $('mode').title=dark?'切换到浅色':'切换到深色';
  $('mode').setAttribute('aria-pressed',String(dark));
}
theme();
$('mode').onclick=()=>{root.classList.toggle('dark');theme()};
function zoom(percent){
  size=Math.max(75,Math.min(180,percent));
  $('zoom').textContent=size+'%';
  root.style.setProperty('--size',(size*.17)+'px');
}
$('less').onclick=()=>zoom(size-10);
$('more').onclick=()=>zoom(size+10);
$('zoom').onclick=()=>zoom(100);
function setRaw(isRaw){
  source.hidden=!isRaw;article.hidden=isRaw;
  $('plain').setAttribute('aria-pressed',String(isRaw));$('render').setAttribute('aria-pressed',String(!isRaw));
  window.scrollTo(0,0);
}
$('plain').onclick=()=>setRaw(true);$('render').onclick=()=>setRaw(false);
function codeCopy(b,txt){
  const t=document.createElement('textarea');t.value=txt;
  t.style.cssText='position:fixed;left:-9999px;top:0';document.body.append(t);t.select();
  try {b.textContent=document.execCommand('copy')?'已复制':'请手动复制'} catch {b.textContent='请手动复制'}
  t.remove();b.focus({preventScroll:true});setTimeout(()=>b.textContent='复制代码',1600);
}
function show(s,demo=false){
 if(typeof s!=='string'||!s.trim()){ $('state').textContent='未找到复制的文字';return }
 source.textContent=s;
 $('render').disabled=true;
 article.replaceChildren();
 if(s.length>600000){$('state').textContent='内容较长，已显示原文'; setRaw(true);return}
 try{
  const md=markdownit({html:false,linkify:false,breaks:false,typographer:false,
   highlight:(code,lang)=>{
    const key=lang.toLowerCase();
    if(code.length>60000||!key||!hljs.getLanguage(key))return '';
    try{return hljs.highlight(code,{language:key,ignoreIllegals:true}).value}catch{return ''}
   }
  }).use(texmath,{engine:katex,delimiters:['dollars','brackets'],katexOptions:{trust:false,throwOnError:false,maxSize:10,maxExpand:800,output:'html'}});
  md.renderer.rules.image=(tokens,i)=>md.utils.escapeHtml(tokens[i].content||'[图片]');
  const html=md.render(s);
  const frag=DOMPurify.sanitize(html,{RETURN_DOM_FRAGMENT:true,ADD_TAGS:['eq','eqn'],FORBID_TAGS:['iframe','object','embed','form','style','script','img','video','audio','input','button'],FORBID_ATTR:['href','src','srcset','xlink:href','id','name']});
  article.append(frag);
  article.querySelectorAll('table').forEach(el=>{let box=document.createElement('div');box.className='tablebox';el.before(box);box.append(el)});
  article.querySelectorAll('pre > code').forEach(el=>{
   const lang=[...el.classList].find(t=>t.startsWith('language-'));
   const box=document.createElement('div'),bar=document.createElement('div'),copy=document.createElement('button'),pre=el.parentNode;
   el.classList.add('hljs');box.className='codebox';bar.className='bar';bar.textContent=lang?lang.slice(9).toUpperCase():'CODE';
   copy.textContent='复制代码';copy.onclick=()=>codeCopy(copy,el.textContent);bar.append(copy);pre.before(box);box.append(bar,pre);
  });
  $('state').textContent=demo?'排版示例':'已复制的回答';
  $('render').disabled=false;
  setRaw(false);
 }catch(e){$('state').textContent='排版失败，已显示原文';setRaw(true)}
}
document.addEventListener('paste',e=>{if(e.clipboardData){e.preventDefault();show(e.clipboardData.getData('text/plain'))}});
if(window.chrome?.webview)window.chrome.webview.addEventListener('message',e=>show(e.data));
show($('example').content.textContent.trim(),true);
