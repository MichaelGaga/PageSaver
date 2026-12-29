// Runs the real PageSaver.exe on real Windows against a made-up web site on this PC, and checks what it saves.
// node real.js TEST.exe NEWER.exe : the first is built with -define:TEST, so it can be pointed at pretend releases.
const http=require('http'),fs=require('fs'),path=require('path'),cp=require('child_process'),crypto=require('crypto'),{site,items,set}=require('./driver.js');
const [exe0,newer]=process.argv.slice(2).map(p=>path.resolve(p)),shots=path.resolve('out/shots');fs.mkdirSync(shots,{recursive:true});
let ok=0,bad=0,t0=Date.now();const is=(n,g,m="")=>{const at=" ("+Math.round((Date.now()-t0)/1000)+" s)";t0=Date.now();g?(ok++,console.log("ok   "+n+at)):(bad++,console.log("BAD  "+n+at+"  "+String(m).slice(0,900)))},nap=s=>new Promise(r=>setTimeout(r,s*1000));
const until=async(f,s=30)=>{for(let e=Date.now()+s*1000;Date.now()<e;await nap(.3)){try{const r=await f();if(r)return r}catch{}}return null};

// ---- the web site
const W='http://localhost:48080',page=(t,b)=>`<!DOCTYPE html><html><head><title>${t}</title><style>body{font:16px sans-serif;background:url(/img/bg.png)}li{display:inline-block;width:180px;margin:8px}li img{width:160px;height:120px;display:block}</style></head><body>${b}</body></html>`;
const css='<style>body{font:16px sans-serif}li{display:inline-block;width:180px;margin:8px;vertical-align:top}li img{width:160px;height:120px;display:block}</style>';
const seen=[];
http.createServer((q,r)=>{
 const u=new URL(q.url,W),k=u.pathname;seen.push(q.url);
 if(k.startsWith('/img/')){const h=[...k].reduce((a,c)=>(a*31+c.charCodeAt(0))%360,7);r.setHeader('content-type','image/svg+xml');return r.end(`<svg xmlns="http://www.w3.org/2000/svg" width="320" height="240"><rect width="320" height="240" fill="hsl(${h},70%,55%)"/><circle cx="160" cy="120" r="70" fill="hsl(${(h+120)%360},80%,40%)"/></svg>`)}
 r.setHeader('content-type','text/html; charset=utf-8');
 if(k.startsWith('/part/')){const[,,n,p]=k.split('/');return r.end(items(n,+p,20))}
 if(k==='/morebtn')return r.end(page('More button',`<ul id=l>${items('mb',1,20)}</ul><button id=n>Load more</button><script>let p=1;n.onclick=async()=>{l.insertAdjacentHTML('beforeend',await(await fetch('/part/mb/'+ ++p)).text());if(p>=3)n.remove()}</script>`));
 if(k==='/endless')return r.end(page('Endless',`<ul id=l>${items('en',1,40)}</ul><script>let p=2,busy=0;onscroll=async()=>{if(busy||p>=5||scrollY+innerHeight<document.documentElement.scrollHeight-200)return;busy=1;l.insertAdjacentHTML('beforeend',await(await fetch('/part/en/'+ ++p)).text());busy=0}</script>`));
 if(k==='/app')return r.end(page('App',`<ul id=l>${items('ap',1,20)}</ul><div class=pagination><button id=n>Next</button></div><script>let p=1;n.onclick=async()=>{l.innerHTML=await(await fetch('/part/ap/'+ ++p)).text();if(p>=3)n.disabled=true}</script>`));
 if(k==='/files')return r.end(page('Files',`<ul>${[1,2,3,4].map(i=>`<li><a href="${i===2?'/get':'/doc/item-'+i}">A thing to read, number ${i}</a></li>`).join('')}</ul>`));
 if(k==='/get'){r.setHeader('content-disposition','attachment; filename=x.bin');r.setHeader('content-type','application/octet-stream');return r.end('data')}
 if(k==='/alert')return r.end(page('Alert',`<p>Pop-up page.</p><script>alert('hello');confirm('sure?')</script>`));
 let a=site(W+q.url);if(Array.isArray(a)){r.statusCode=a[0];a=a[1]}r.end(a.replace('</head>',css+'</head>'))}).listen(48080);

// ---- pretend releases on GitHub
let latest=null,files={},got=0;
http.createServer((q,r)=>{if(q.url.endsWith('/latest/download/latest.json')){if(!latest){r.statusCode=404;return r.end()}return r.end(JSON.stringify(latest))}
 const m=/\/download\/v([\d.]+)\/PageSaver\.exe$/.exec(q.url);if(m&&files[m[1]]){got++;return r.end(files[m[1]])}r.statusCode=404;r.end()}).listen(48081);
const release=(v,b,sum)=>{files[v]=b;latest={Version:v,Sum:sum||crypto.createHash('sha256').update(b).digest('hex')}};

// ---- the app
const data=path.join(process.env.LOCALAPPDATA,'Page Saver'),home=path.resolve('out/run'),exe=path.join(home,'PageSaver.exe'),save=path.join(home,'Saved'),key='ps_test'+'0'.repeat(41);
fs.rmSync(home,{recursive:true,force:true});fs.mkdirSync(save,{recursive:true});fs.copyFileSync(exe0,exe);fs.mkdirSync(data,{recursive:true});
fs.writeFileSync(path.join(data,'settings.txt'),`folder=${save}\r\nguide=seen\r\nguide2=seen\r\nkey=${key}\r\nwait=0\r\nversion=2.0\r\ntold=1\r\n`);
const env={...process.env,PAGESAVER_UPDATES:'http://127.0.0.1:48081/releases'},ps=(s,t=60)=>cp.spawnSync('powershell',['-NoProfile','-Command',s],{encoding:'utf8',timeout:t*1000});
const open=(...a)=>cp.spawn(exe,a,{env,detached:true,stdio:'ignore'}).unref(),running=()=>+ps("(Get-Process PageSaver -ErrorAction SilentlyContinue | measure).Count").stdout;
const call=async(m,p,b)=>{const r=await fetch('http://127.0.0.1:47860'+p,{method:m,headers:{Authorization:'Bearer '+key,'Content-Type':'application/json'},body:b&&JSON.stringify(b)});return r.json()};
const doing=async(o,at='/save')=>{let j=await call('POST',at,{wait_seconds:0,wait:120,...o});return j};
const shot=n=>ps(`Add-Type -AssemblyName System.Windows.Forms,System.Drawing;$b=[Windows.Forms.SystemInformation]::VirtualScreen;$i=New-Object Drawing.Bitmap $b.Width,$b.Height;$g=[Drawing.Graphics]::FromImage($i);$g.CopyFromScreen($b.X,$b.Y,0,0,$i.Size);$i.Save('${path.join(shots,n+'.png')}')`);
// clicks a button in any of the app's own windows with the mouse, found by its words; when it isn't there, says what is
const press=n=>{const r=ps(`Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes;Add-Type 'using System;using System.Runtime.InteropServices;public class M{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,uint d,IntPtr e);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);}';[M]::SetProcessDPIAware()|out-null;$A=[Windows.Automation.AutomationElement];$all=@();$ids=@(Get-Process PageSaver | % Id);foreach($w in $A::RootElement.FindAll('Children',[Windows.Automation.Condition]::TrueCondition)){if($ids -notcontains $w.Current.ProcessId){continue};foreach($e in $w.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition)){$n=$e.Current.Name;$b=$e.Current.BoundingRectangle;$all+=($w.Current.Name+' > '+$n+' '+$b);if($n -eq '${n}' -and $e.Current.AutomationId -ne 'Close'){$h=[IntPtr]$w.Current.NativeWindowHandle;[M]::SetWindowPos($h,[IntPtr](-1),0,0,0,0,19)|out-null;Start-Sleep -m 300;[M]::SetCursorPos($b.X+$b.Width/2,$b.Y+$b.Height/2)|out-null;Start-Sleep -m 200;[M]::mouse_event(2,0,0,0,0);Start-Sleep -m 80;[M]::mouse_event(4,0,0,0,0);'pressed';exit}}};$all -join '; '`);return(r.stdout.trim()||r.stderr)};
const names=()=>press('no such button').replace(/[^;]*> +;/g,'');
const close=()=>ps("Add-Type 'using System;using System.Runtime.InteropServices;public class C{[DllImport(\"user32.dll\")]public static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);}';Get-Process PageSaver | % { [C]::PostMessage($_.MainWindowHandle,0x112,[IntPtr]0xF060,[IntPtr]0) }"),gone=s=>until(()=>running()===0,s),version=async()=>(await call('GET','/')).version;
const F=(...p)=>path.join(save,...p),has=(f,t)=>fs.existsSync(f)&&fs.readFileSync(f,'utf8').includes(t);
function zip(f){const b=fs.readFileSync(f),z=[];let i=b.lastIndexOf(Buffer.from('PK\x05\x06','latin1')),n=b.readUInt16LE(i+10),p=b.readUInt32LE(i+16);while(n--){const l=b.readUInt16LE(p+28),at=b.readUInt32LE(p+42);z.push({name:b.toString('utf8',p+46,p+46+l),size:b.readUInt32LE(p+24),at,b});p+=46+l+b.readUInt16LE(p+30)+b.readUInt16LE(p+32)}return z}

(async()=>{
 open('--quiet');is('starts, and answers',await until(version,60),'no answer');await nap(3);shot('1 started');
 // updates
 const now=await version(),b=fs.readFileSync(newer);release('97.0',b,'0'.repeat(64));press('Version '+now.replace(/\.0$/,''));await nap(6);is('a wrong download is refused',(await version())===now&&!fs.existsSync(path.join(data,'Update','PageSaver.exe')));
 release('98.0',b);press('Version '+now.replace(/\.0$/,''));is('finds the new version',await until(()=>fs.existsSync(path.join(data,'Update','PageSaver.exe')),30),got);await nap(1);shot('4 update ready');
 let u=press('Update to 98.0');is('update button',u==='pressed',u);is('the new version takes over',await until(async()=>(await version())==='98.0.0',60),await version().catch(e=>e)+' '+fs.readdirSync(home)+' '+names());await nap(3);shot('5 updated');is('one copy left',running()===1,running());
 is('the old one is cleared away',await until(()=>fs.readdirSync(home).filter(f=>/^PageSaver/.test(f)).length===1,30),fs.readdirSync(home));
 let j=await doing({url:W+'/plain',folder_name:'After'});is('still saves after the update',j.pages_saved===1,JSON.stringify(j));
 release('99.0',fs.readFileSync(path.join(process.env.WINDIR,'System32','where.exe')));press('Version 98.0');await until(()=>got>=3,30);await nap(2);j=press('Update to 99.0');is('press the broken one',j==='pressed',j);await nap(5);
 is('a version that doesn\'t start is put back',await until(async()=>(await version())==='98.0.0',90));await nap(3);shot('6 went back');

 for(let n=1;n<=30;n++){release('99.'+n,fs.readFileSync(path.join(process.env.WINDIR,'System32','where.exe')));await nap(2);const g=got;press('Version 98.0');await until(()=>got>g,20);await nap(1);const q=press('Update to 99.'+n);await nap(3);const w=await until(async()=>(await version())==='98.0.0',40);let t='';try{t=fs.readFileSync(path.join(data,'trouble.txt'),'utf8')}catch{}is('round '+n,q==='pressed'&&w&&(process.env.QUIET||!fs.existsSync(path.join(data,'trouble.txt'))),q.slice(0,80)+' running '+running()+' '+fs.readdirSync(home)+' '+t.replace(/\s+/g,' ')+' '+names());if(!w)break;await nap(2)}
 console.log(ok+' pass, '+bad+' fail');
})().catch(e=>{console.log('BAD  threw '+e.stack);bad++}).finally(()=>{shot('9 end');ps("Get-Process PageSaver -ErrorAction SilentlyContinue | Stop-Process -Force");cp.spawnSync('schtasks',['/delete','/tn','Page Saver','/f']);process.exit(bad?1:0)});
