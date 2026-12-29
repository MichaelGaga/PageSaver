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
 if(k==='/signin')r.setHeader('set-cookie','who=mia; Max-Age=999999; Path=/');
 if(k==='/signin'||k==='/who')return r.end(page('Who',`<p>${/who=mia/.test(q.headers.cookie||'')?'Signed in as mia':'Nobody'}</p>`));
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
const call=async(m,p,b,at=47860)=>{const r=await fetch('http://127.0.0.1:'+at+p,{method:m,headers:{Authorization:'Bearer '+key,'Content-Type':'application/json'},body:b&&JSON.stringify(b)});return r.json()};
const doing=async(o,at='/save')=>{let j=await call('POST',at,{wait_seconds:0,wait:120,...o});return j};
const shot=n=>ps(`Add-Type -AssemblyName System.Windows.Forms,System.Drawing;$b=[Windows.Forms.SystemInformation]::VirtualScreen;$i=New-Object Drawing.Bitmap $b.Width,$b.Height;$g=[Drawing.Graphics]::FromImage($i);$g.CopyFromScreen($b.X,$b.Y,0,0,$i.Size);$i.Save('${path.join(shots,n+'.png')}')`);
// clicks a button in any of the app's own windows with the mouse, found by its words; when it isn't there, says what is
const press=n=>{const r=ps(`Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes;Add-Type 'using System;using System.Runtime.InteropServices;public class M{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,uint d,IntPtr e);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);}';[M]::SetProcessDPIAware()|out-null;$A=[Windows.Automation.AutomationElement];$all=@();$ids=@(Get-Process PageSaver | % Id);foreach($w in $A::RootElement.FindAll('Children',[Windows.Automation.Condition]::TrueCondition)){if($ids -notcontains $w.Current.ProcessId){continue};foreach($e in $w.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition)){$n=$e.Current.Name;$b=$e.Current.BoundingRectangle;$all+=($w.Current.Name+' > '+$n+' '+$b);if($n -eq '${n}' -and $e.Current.AutomationId -ne 'Close'){$h=[IntPtr]$w.Current.NativeWindowHandle;[M]::SetWindowPos($h,[IntPtr](-1),0,0,0,0,19)|out-null;Start-Sleep -m 300;[M]::SetCursorPos($b.X+$b.Width/2,$b.Y+$b.Height/2)|out-null;Start-Sleep -m 200;[M]::mouse_event(2,0,0,0,0);Start-Sleep -m 80;[M]::mouse_event(4,0,0,0,0);'pressed';exit}}};$all -join '; '`);return(r.stdout.trim()||r.stderr)};
const names=()=>press('no such button').replace(/[^;]*> +;/g,'');
const close=()=>ps("Add-Type 'using System;using System.Runtime.InteropServices;public class C{[DllImport(\"user32.dll\")]public static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);}';Get-Process PageSaver | % { [C]::PostMessage($_.MainWindowHandle,0x112,[IntPtr]0xF060,[IntPtr]0) }"),gone=s=>until(()=>running()===0,s),version=async()=>(await call('GET','/')).version;
const F=(...p)=>path.join(save,...p),has=(f,t)=>fs.existsSync(f)&&fs.readFileSync(f,'utf8').includes(t);
function zip(f){const b=fs.readFileSync(f),z=[];let i=b.lastIndexOf(Buffer.from('PK\x05\x06','latin1')),n=b.readUInt16LE(i+10),p=b.readUInt32LE(i+16);while(n--){const l=b.readUInt16LE(p+28),at=b.readUInt32LE(p+42);z.push({name:b.toString('utf8',p+46,p+46+l),size:b.readUInt32LE(p+24),at,b});p+=46+l+b.readUInt16LE(p+30)+b.readUInt16LE(p+32)}return z}

(async()=>{
 ps('Set-DisplayResolution -Width 1920 -Height 1080 -Force');await nap(2);   // where Windows lets it
 open('--quiet');is('starts, and answers',await until(version,60),'no answer');await nap(3);shot('1 started');await require('./panel.js')({ps,press,is});
 // updates
 const now=await version(),b=fs.readFileSync(newer);release('97.0',b,'0'.repeat(64));press('Version '+now.replace(/\.0$/,''));await nap(6);is('a wrong download is refused',(await version())===now&&!fs.existsSync(path.join(data,'Update','PageSaver.exe')));
 release('98.0',b);press('Version '+now.replace(/\.0$/,''));is('finds the new version',await until(()=>fs.existsSync(path.join(data,'Update','PageSaver.exe')),30),got);await nap(1);shot('4 update ready');
 let u=press('Update to 98.0');is('update button',u==='pressed',u);is('the new version takes over',await until(async()=>(await version())==='98.0.0',60),await version().catch(e=>e)+' '+fs.readdirSync(home)+' '+names());await nap(3);shot('5 updated');is('one copy left',running()===1,running());
 is('the old one is cleared away',await until(()=>fs.readdirSync(home).filter(f=>/^PageSaver/.test(f)).length===1,30),fs.readdirSync(home));
 let j=await doing({url:W+'/plain',folder_name:'After'});is('still saves after the update',j.pages_saved===1,JSON.stringify(j));
 release('99.0',fs.readFileSync(path.join(process.env.WINDIR,'System32','where.exe')));press('Version 98.0');await until(()=>got>=3,30);await nap(2);j=press('Update to 99.0');is('press the broken one',j==='pressed',j);await nap(5);
 is('a version that doesn\'t start is put back',await until(async()=>(await version())==='98.0.0',90));await nap(3);shot('6 went back');

 // saving
 j=await doing({url:W+'/next',save_as:['html','pdf','picture'],item_pages:true,max_items:4,excel_list:true,folder_name:'Shop'}),d=fs.existsSync(F('Shop'))?fs.readdirSync(F('Shop')):[];
 is('four pages and four items',j.pages_saved===4&&j.items_saved===4&&j.items_found===40,JSON.stringify(j)+d);shot('2 saved');
 const p1=F('Shop','001 - Next shop, page 1');is('html is whole and offline',has(p1+'.html','next item 1<')&&/src="data:image\/svg/.test(fs.readFileSync(p1+'.html','utf8')));
 is('list opens the saved item',has(p1+'.html','Item%20001%20-%20next%20item%201.html'));is('item page',has(F('Shop','Item 002 - next item 2.html'),'Colour zebra2.'));
 const pdf=fs.existsSync(p1+'.pdf')?fs.readFileSync(p1+'.pdf'):Buffer.alloc(0);is('pdf',pdf.slice(0,4)+''==='%PDF'&&pdf.length>5000,pdf.length);const png=fs.existsSync(p1+'.png')?fs.readFileSync(p1+'.png'):Buffer.alloc(30);is('picture',png.slice(1,4)+''==='PNG'&&png.readUInt32BE(16)>400,png.length);
 const x=F('Shop','Excel list.xlsx'),z=fs.existsSync(x)?zip(x):[],m=z.filter(e=>e.name.startsWith('xl/media'));is('excel list with 40 small pictures',m.length===40&&m.every(e=>e.size>600&&e.name.endsWith('.jpeg')),z.map(e=>e.name+':'+e.size).slice(0,12));
 j=await doing({url:W+'/morebtn',folder_name:'More'});is('load more is one long page',j.pages_saved===1&&has(F('More','001 - More button.html'),'mb item 60<'),JSON.stringify(j));
 j=await doing({url:W+'/endless',folder_name:'Endless',excel_list:true});is('endless scroll',j.pages_saved===1&&j.items_found===100&&has(F('Endless','001 - Endless.html'),'en item 100<'),JSON.stringify(j));
 j=await doing({url:W+'/app',folder_name:'App'});is('app with one address',j.pages_saved===3&&has(F('App','003 - App.html'),'ap item 60<'),JSON.stringify(j));
 j=await doing({url:W+'/nums',folder_name:'Nums',max_pages:2});is('page numbers, with a limit',j.pages_saved===2&&/limit of 2/.test(j.message),JSON.stringify(j));
 j=await doing({url:W+'/files',folder_name:'Files',item_pages:true});is('a download is passed over',j.items_saved===3&&/1 item couldn't/.test(j.message),JSON.stringify(j));
 j=await doing({url:W+'/alert',folder_name:'Alert'});is('messages from a site don\'t hold it up',j.pages_saved===1,JSON.stringify(j));
 j=await doing({url:'http://localhost:48099/x'});is('a site that is down',j.state==='problem',JSON.stringify(j));
 j=await doing({url:W+'/get'});is('an address that is a file',j.state==='problem'&&/file, not a page/.test(j.message),JSON.stringify(j));
 j=await doing({urls:[W+'/gal',W+'/plain']},'/queue');is('queue',j.jobs.length===2&&j.jobs.every(q=>q.state==='done')&&j.jobs[0].pages_saved===2,JSON.stringify(j));
 j=await until(async()=>{const s=await call('GET','/search?q=zebra2');return s.found&&s},10);is('search',j&&j.pages.some(p=>/Item 002/.test(p.file)),JSON.stringify(j));
 await require('./control.js')({call,is,W,F,other:path.join(home,'Other')});
 j=await call('POST','/watching',{url:W+'/fresh',every_hours:24,name:'Fresh',folder_name:'Fresh',wait_seconds:0});let w=j.site;j=await call('POST',`/watching/${w}/check?wait=120`,{});is('first check takes everything',(await until(async()=>(await call('GET','/jobs/'+j.job)).state==='done',60))&&fs.readdirSync(F('Fresh')).length===25,JSON.stringify(j));
 set({top:28});j=await call('POST',`/watching/${w}/check?wait=120`,{});is('then only what is new',j.items_saved===3,JSON.stringify(j));
 const plan=()=>cp.spawnSync('schtasks',['/query','/tn','Page Saver','/xml'],{encoding:'utf8'});is('Windows took the schedule',(await until(()=>plan().status===0,20))&&plan().stdout.includes('--due')&&plan().stdout.includes('PT1H'),plan().stdout+plan().stderr);
 // closed to the tray
 const at=()=>ps("Add-Type 'using System;using System.Runtime.InteropServices;[StructLayout(LayoutKind.Sequential)]public class R{public int l,t,r,b;[DllImport(\"user32.dll\")]public static extern bool GetWindowRect(IntPtr h,[Out]R r);[DllImport(\"user32.dll\")]public static extern int GetWindowLong(IntPtr h,int i);}';$h=(Get-Process PageSaver).MainWindowHandle;$r=New-Object R;[R]::GetWindowRect($h,$r)|out-null;''+$r.l+' '+(([R]::GetWindowLong($h,-20) -band 128))").stdout.trim();
 const seen0=at();close();await nap(3);const hid=at();is('closing keeps it running, off the screen and the taskbar',running()===1&&/^-3\d{4} 128$/.test(hid)&&/^-?\d{1,3} 0$/.test(seen0),seen0+' | '+hid);
 j=await doing({url:W+'/next',save_as:['html','pdf','picture'],max_pages:2,excel_list:true,folder_name:'Tray'});const t1=F('Tray','001 - Next shop, page 1'),tz=fs.existsSync(F('Tray','Excel list.xlsx'))?zip(F('Tray','Excel list.xlsx')).filter(e=>e.name.startsWith('xl/media')):[];
 is('saves everything from the tray',j.pages_saved===2&&fs.statSync(t1+'.pdf').size>5000&&fs.statSync(t1+'.png').size>.8*fs.statSync(p1+'.png').size&&tz.length===20&&tz.every(e=>e.size>600),JSON.stringify(j)+tz.map(e=>e.size));
 j=await doing({url:W+'/endless',folder_name:'Tray scroll'});is('scrolls from the tray',has(F('Tray scroll','001 - Endless.html'),'en item 100<'),JSON.stringify(j));
 open();await nap(5);is('opening it again brings it up',running()===1&&at()===seen0,running()+' '+at());shot('2 back from the tray');
 j=press('Quit');is('quits',j==='pressed'&&await gone(20),j);

 // the check that Windows starts by itself
 set({top:30});const wf=path.join(data,'watching.txt');fs.writeFileSync(wf,fs.readFileSync(wf,'utf8').replace(/"next":"[^"]+"/,'"next":"2026-01-01T00:00:00"'));
 const go=cp.spawnSync('schtasks',['/run','/tn','Page Saver'],{encoding:'utf8'});is('checks while closed, started by Windows',await until(()=>fs.existsSync(F('Fresh 3'))&&fs.readdirSync(F('Fresh 3')).length===2,60),go.stdout+go.stderr+fs.readdirSync(save));
 await nap(3);shot('3 checked while closed');j=press('Close');is('its pop-up closes it',j==='pressed'&&await gone(20),j+' '+running());
 open('--quiet');await until(version,60);await call('DELETE','/watching/'+w);is('schedule goes with the last site',await until(()=>plan().status!==0,20));

 // an update that was found goes in on closing
 const b2=Buffer.concat([fs.readFileSync(newer),Buffer.from('later')]);release('99.5',b2);press('Version 98.0');await until(()=>got>=4,30);await nap(2);j=press('Quit');is('quitting puts the update in',j==='pressed'&&(await gone(20))&&fs.readFileSync(exe).equals(b2),j+fs.readdirSync(home));
 open();await until(version,60);await nap(6);const b3=Buffer.concat([b2,Buffer.from('still')]);release('99.6',b3);press('Version 98.0');await until(()=>got>=5,30);await nap(2);close();
 is('updates by itself in the tray',(await until(()=>fs.readFileSync(exe).equals(b3),75))&&(await until(version,60))==='98.0.0'&&running()===1&&/^-3\d{4} 128$/.test(at()),fs.readdirSync(home)+' '+running()+' '+at());

 // portable: everything next to the exe, and then the whole folder on another PC
 open();await nap(3);await doing({url:W+'/signin',folder_name:'Sign in'});await doing({url:W+'/who',folder_name:'Who 1'});is('signed in to a site',has(F('Who 1','001 - Who.html'),'Signed in as mia'));
 const near=path.join(home,'Page Saver data'),mark=path.join(near,'portable.txt'),opened=async()=>await until(version,90)&&running()===1;
 j=press('Portable');await nap(2);shot('7 portable asks');u=press('Yes');is('everything goes next to the exe',j==='pressed'&&u==='pressed'&&await until(()=>fs.existsSync(mark),60)&&await until(opened,90),j+u+' '+fs.readdirSync(home)+' '+running());await nap(3);shot('8 portable');
 const kept=has(path.join(near,'settings.txt'),'folder=.\\Saved')&&has(path.join(near,'library.txt'),'{"file":".\\\\Saved');is('kept without a drive letter',kept,fs.readFileSync(path.join(near,'settings.txt'),'utf8').replace(/key=.*/,''));
 await doing({url:W+'/who',folder_name:'Who 2'});is('still signed in',has(F('Who 2','001 - Who.html'),'Signed in as mia'));
 j=press('Quit');is('quits when portable',j==='pressed'&&await gone(20),j);
 const away=path.resolve('out/another pc'),stick=path.join(away,'PageSaver.exe'),hidden=data+' of the first PC';fs.rmSync(away,{recursive:true,force:true});fs.rmSync(hidden,{recursive:true,force:true});
 is('nothing holds the folder',await until(()=>{fs.renameSync(home,away);return 1},30));await until(()=>{fs.renameSync(data,hidden);return 1},30);
 const from=p=>cp.spawn(p,[],{env,detached:true,stdio:'ignore'}).unref();ps('Set-DisplayResolution -Width 1366 -Height 768 -Force');await nap(2);from(stick);is('opens in another place',await until(opened,90),running());await nap(2);await require('./panel.js')({ps,press,is});   // on a small laptop's screen
 j=await call('GET','/search?q=zebra2');is('search finds the pages there',j.found>0&&j.pages.every(p=>p.file.startsWith(away)),JSON.stringify(j).slice(0,400));
 j=await doing({url:W+'/plain',folder_name:'There'});is('saves there',j.pages_saved===1&&j.folder===path.join(away,'Saved','There')&&fs.existsSync(j.folder),JSON.stringify(j));is('leaves nothing on the PC',!fs.existsSync(data));
 press('Quit');await gone(20);
 // the PC's own Page Saver open next to it
 fs.renameSync(hidden,data);const own=path.resolve('out/own');fs.mkdirSync(own,{recursive:true});fs.copyFileSync(newer,path.join(own,'PageSaver.exe'));from(path.join(own,'PageSaver.exe'));await until(version,60);from(stick);
 is('both can be open',await until(async()=>(await call('GET','/',null,47861)).version&&running()===2,90),running());ps(`Get-Process PageSaver | ? {$_.Path -like '*\\own\\*'} | Stop-Process -Force`);await until(()=>running()===1,20);
 j=press('Portable');await nap(2);u=press('Yes');is('everything goes back to the PC',j==='pressed'&&u==='pressed'&&await until(()=>!fs.existsSync(path.join(away,'Page Saver data')),90)&&await until(async()=>(await call('GET','/',null,47861)).version&&running()===1,60),j+u+' '+fs.readdirSync(away)+' '+running());
 is('with the pages where they were',has(path.join(data,'settings.txt'),'folder='+path.join(away,'Saved'))&&fs.existsSync(path.join(away,'Saved','There')),fs.readFileSync(path.join(data,'settings.txt'),'utf8').replace(/key=.*/,''));shot('8 back on the PC');
 console.log(ok+' pass, '+bad+' fail');
})().catch(e=>{console.log('BAD  threw '+e.stack);bad++}).finally(()=>{shot('9 end');ps("Get-Process PageSaver -ErrorAction SilentlyContinue | Stop-Process -Force");cp.spawnSync('schtasks',['/delete','/tn','Page Saver','/f']);process.exit(bad?1:0)});
