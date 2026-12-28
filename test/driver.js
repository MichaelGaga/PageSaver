// Stand-in browser for the tests: jsdom plus a made-up web site. One JSON command per line.
const main=require.main===module,{JSDOM,VirtualConsole}=main?require('jsdom'):{};const net=require('net');let out=process.stdout,rl={on(e,f){this.f=f}};if(!main);else if(process.argv[2]){net.createServer(c=>{require('readline').createInterface({input:c}).on('line',l=>{out=c;rl.f(l)});c.on('error',()=>{})}).listen(+process.argv[2],'127.0.0.1')}else require('readline').createInterface({input:process.stdin}).on('line',l=>rl.f(l));
const lib=require('fs').readFileSync(__dirname+'/../src/page.js','utf8');
let d=null,url='about:blank',status=0,failure=null,lastHref='',hits={},signed=false,human=false,top=25,gone=0,changed='';
const esc=s=>s.replace(/&/g,'&amp;').replace(/"/g,'&quot;');
const items=(k,p,n=10)=>Array.from({length:n},(_,i)=>`<li><a href="/${k}/item-${(p-1)*n+i+1}"><img src="/img/${k}-${(p-1)*n+i+1}.png">${k} item ${(p-1)*n+i+1}</a><span>$${(p*7+i)}.99</span></li>`).join('');
const nav='<header><a href="/">Home</a><a href="/about">About</a><a href="/contact">Contact us</a></header>';
const pg=(t,b,h='')=>`<!DOCTYPE html><html><head><title>${t}</title><style>body{color:#222;background:url(/bg.png)}</style>${h}</head><body>${nav}${b}</body></html>`;
function site(u){const x=new URL(u),k=x.pathname.split('/')[1],q=n=>+(x.searchParams.get(n)||1);hits[u]=(hits[u]||0)+1;
 const it=/\/(\w+)\/item-(\d+)$/.exec(x.pathname);if(it){const n=+it[2];if(it[1]==='next'&&n===5||gone===n)return[404,pg('Not found','<h1>Gone</h1>')];if(it[1]==='down')return[500,pg('Error','<h1>Error</h1>')];if(it[1]==='guard'&&n===3&&!human)return[403,`<html><head><title>Just a moment...</title></head><body>Checking</body></html>`];return pg(`${it[1]} item ${n}`,`<h1>${it[1]} item ${n}</h1><p>Everything about number ${n}. Colour zebra${n}.</p><form><input name=u><input type=password></form><p>${'Long words here. '.repeat(120)}</p><a href="/${it[1]}">Back to the list</a>`)}
 if(k==='next'){const p=q('page');return pg('Next shop, page '+p,`<ul>${items(k,p)}</ul><div class="pagination">${p>1?`<a href="?page=${p-1}">Previous</a>`:''}${p<4?`<a href="?page=${p+1}">Next</a>`:'<span class="disabled">Next</span>'}</div>`)}
 if(k==='nums'){const p=+(x.pathname.split('/')[3]||1);if(p>5)return[404,pg('Not found','<h1>Not found</h1>')];return pg('Numbers',`<ul>${items(k,p)}</ul><ul class="page-numbers">${[1,2,3,4,5].map(n=>n===p?`<li><span class="current">${n}</span></li>`:`<li><a href="/nums/page/${n}/">${n}</a></li>`).join('')}</ul>`)}
 if(k==='fresh'){const p=q('page'),a=[];for(let n=top-(p-1)*10;n>top-p*10&&n>0;n--)a.push(n);return pg('Fresh finds',`<ul>${a.map(n=>`<li><a href="/fresh/item-${n}"><img src="/img/f-${n}.png">Fresh find number ${n}</a><span>$${n}.50</span></li>`).join('')}</ul><div class="pagination">${top>p*10?`<a href="?page=${p+1}">Next</a>`:''}</div>`)}
 if(k==='down'||k==='guard')return pg('List '+k,`<ul>${items(k,1)}</ul>`);
 if(k==='notice')return pg('Notice board',`<h1>Notices</h1><p>Open on Monday.</p><p>${changed}</p>`);
 if(k==='gap'){const p=q('p');if(p>3)return[404,pg('Not found','<h1>Not found</h1>')];return pg('Gap '+p,`<ul>${items(k,p)}</ul>`)}
 if(k==='repeat'){const p=Math.min(q('p'),3);return pg('Repeat',`<ul>${items(k,p)}</ul><a rel="next" href="?p=${q('p')+1}">Next</a>`)}
 if(k==='circle'){const p=q('p');return pg('Circle '+p,`<ul>${items(k,p)}</ul><a href="?p=${p%3+1}">Next</a>`)}
 if(k==='drop'){const p=q('page');return pg('Drop',`<ul>${items(k,p)}</ul><form>Page <select id=s name=page>${[1,2,3].map(n=>`<option ${n===p?'selected':''}>${n}</option>`).join('')}</select></form>`)}
 if(k==='count'){const p=q('page');return pg('Count '+p,p>3?'<p>No results.</p>':`<ul>${items(k,p)}</ul>`)}
 if(k==='fake'){return pg('Fake',`<ul id=l>${items(k,1)}</ul><div class=pager><button>Next</button></div><p>[1] <a href="/nums/page/2/">[2]</a></p>`)}
 if(k==='swap'){return pg('Swap',`<ul id=l>${items(k,1)}</ul><button id=n>Load more</button>`)}
 if(k==='gal'){const p=+(x.pathname.split('/')[2]||1);return pg('Galleries',`<div id="gallery-list"><ul>${items(k,p)}</ul><div>${p===1?'<span>1</span>':'<a href="/gal/1">Previous</a> <a href="/gal/1">1</a>'} ${p===2?'<span>2</span>':'<a href="/gal/2">2</a> <a href="/gal/2">Next</a>'}</div></div>`)}
 if(k==='same'){return pg('Same address',`<div class="videos"><ul id=l>${items(k,1)}</ul><div class=pages><a href="/same">1</a><a href="/same">2</a><a href="/same" id=n>Next</a></div></div>`)}
 if(k==='li'){return pg('List items',`<ul id=l>${items(k,1)}</ul><ul><li class="inactive">1</li><li class="active" style="cursor:pointer">2</li><li class="active" style="cursor:pointer" id=n>Next</li></ul>`)}
 if(k==='spa'){return pg('App',`<ul id=l>${items(k,1)}</ul><div class="pagination"><button id=n>Next</button></div>`,'spa')}
 if(k==='more'){return pg('Feed',`<ul id=l>${items(k,1)}</ul><button id=n>Load more</button>`,'more')}
 if(k==='sneaky'){return pg('Sneaky feed',`<ul id=l>${items(k,1,40)}</ul><div class=pager><button id=n>Next</button></div>`,'sneaky')}
 if(k==='busy'){const p=q('p');if(p===2&&hits[u]<3)return[503,pg('Busy','<h1>Busy</h1>')];return pg('Busy shop '+p,`<ul>${items(k,p)}</ul>${p<3?`<a href="?p=${p+1}">Next</a>`:''}`)}
 if(k==='dead'){const p=q('p');if(p===2&&!signed)return[503,pg('Busy','<h1>Busy</h1>')];return pg('Dead '+p,`<ul>${items(k,p)}</ul>${p<3?`<a href="?p=${p+1}">Next</a>`:''}`)}
 if(k==='human'){const p=q('p');if(p===2&&!human)return[403,`<html><head><title>Just a moment...</title></head><body>Checking</body></html>`];return pg('Human '+p,`<ul>${items(k,p)}</ul>${p<3?`<a href="?p=${p+1}">Next</a>`:''}`)}
 if(k==='member'){const p=q('p');if(p===2&&!signed)return pg('Sign in','<form><input name=u><input type=password></form>');return pg('Members '+p,`<ul>${items(k,p)}</ul>${p<3?`<a href="?p=${p+1}">Next</a>`:''}`)}
 if(k==='offset'){const s=+(x.searchParams.get('start')||0);return pg('Offset '+s,`<ul>${items(k,s/10+1)}</ul>`)}
 return pg('One page','<p>Just this page.</p>')}
function open(u){u=new URL(u,url).href;let r=site(u);status=200;if(Array.isArray(r)){status=r[0];r=r[1]}url=u;
 const vc=new VirtualConsole();d=new JSDOM(r,{url:u,runScripts:'outside-only',pretendToBeVisual:true,virtualConsole:vc});const w=d.window;
 w.eval("window.CSS={escape:s=>String(s).replace(/[^\\w-]/g,c=>'\\\\'+c)};Element.prototype.scrollIntoView=function(){};window.scrollTo=function(){}");
 const doc=w.document,k=new URL(u).pathname.split('/')[1],b=doc.getElementById('n'),l=doc.getElementById('l');let p=1;
 Object.defineProperty(w.HTMLImageElement.prototype,'complete',{get(){return true}});
 const sel=doc.getElementById('s');if(sel)sel.onchange=()=>setTimeout(()=>open('/drop?page='+(sel.selectedIndex+1)),30);
 if(b)b.onclick=ev=>{ev.preventDefault();setTimeout(()=>{p++;if(k==='swap'){l.innerHTML=items(k,p);if(p>=3)b.remove();return}if(k==='same'||k==='li'){if(p<=3)l.innerHTML=items(k,p);if(p>=3&&k==='li')b.style.cursor='default';return}if(k==='spa'){l.innerHTML=items(k,p);if(p>=4)b.disabled=true}else if(k==='more'){l.insertAdjacentHTML('beforeend',items(k,p));if(p>=3)b.remove()}else{l.insertAdjacentHTML('beforeend',items(k,p,40));if(p>=3)b.disabled=true}},30)}}
function snap(){const B='----MultipartBoundary--test----',qp=s=>[...Buffer.from(s,'utf8')].map(c=>c===61||c>126||c<32&&c!==10?'='+c.toString(16).toUpperCase().padStart(2,'0'):String.fromCharCode(c)).join('').replace(/(.{70}[^=]{0,2})(?=.)/g,'$1=\r\n');
 let h=d.serialize().replace(/<style>[\s\S]*?<\/style>/,'<link rel="stylesheet" type="text/css" href="cid:css-1@mhtml.blink">').replace(/src="(\/[^"]*)"/g,(m,a)=>`src="${new URL(a,url).href}"`);
 let o=`From: <Saved by Blink>\r\nSnapshot-Content-Location: ${url}\r\nSubject: x\r\nMIME-Version: 1.0\r\nContent-Type: multipart/related;\r\n\ttype="text/html";\r\n\tboundary="${B}"\r\n\r\n\r\n--${B}\r\nContent-Type: text/html\r\nContent-ID: <frame-1@mhtml.blink>\r\nContent-Transfer-Encoding: quoted-printable\r\nContent-Location: ${url}\r\n\r\n${qp(h)}\r\n--${B}\r\nContent-Type: text/css\r\nContent-Transfer-Encoding: quoted-printable\r\nContent-Location: cid:css-1@mhtml.blink\r\n\r\n@charset "utf-8";\r\n\r\nbody { color: rgb(34, 34, 34); background: url("https://t.test/bg.png"); }\r\n`;
 const png=Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==','base64').toString('base64');
 for(const i of ['https://t.test/bg.png',...[...d.window.document.images].map(i=>i.src)])o+=`--${B}\r\nContent-Type: image/png\r\nContent-Transfer-Encoding: base64\r\nContent-Location: ${i}\r\n\r\n${png}\r\n`;
 return o+`--${B}--\r\n`}
rl.on('line',line=>{const c=JSON.parse(line.replace(/^\uFEFF/,''));let r=null;try{
 if(c.do==='go')open(c.url);
 else if(c.do==='js'){r=d.window.eval(c.code);if(r&&r.href!==undefined&&r.kind)lastHref=r.href;if(r==='link'){open(lastHref)}}
 else if(c.do==='snap')r=snap(); else if(c.do==='set'){if(c.human)human=true;if(c.signed)signed=true;if(c.top)top=c.top;if(c.changed)changed=c.changed;if(c.gone)gone=c.gone;if(c.open)open(c.open)} else if(c.do==='hits')r=hits;
}catch(e){r={error:String(e)}}
 out.write(JSON.stringify({url,status,r:r===undefined?null:r})+'\n')});

module.exports={site,items,set(c){if(c.top)top=c.top}};
