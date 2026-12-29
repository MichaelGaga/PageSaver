// Drives a running Page Saver through its API: looking first, choosing items and the Next button, pausing, carrying on, and the main folder.
// call(method, path, body) talks to it, is(name, good, more) notes a result, W is the made-up site, F gives a path in the save folder, other is a second folder.
const fs=require('fs'),nap=s=>new Promise(r=>setTimeout(r,s*1000));
module.exports=async({call,is,W,F,other,sep='\\',real=true})=>{
 const S=o=>JSON.stringify(o),until=async(id,f,s=60)=>{let j;for(let e=Date.now()+s*1000;Date.now()<e;await nap(.2)){j=await call('GET','/jobs/'+id);if(f(j))return j}return j};
 let l=await call('POST','/look',{url:W+'/next'});is('look says what is there',l.state==='done'&&l.items_found===10&&l.items[2].name==='next item 3'&&l.next_page.kind==='next'&&l.buttons[0].selector&&/Next shop/.test(l.title),S(l));
 let j=await call('POST',`/jobs/${l.job}/items`,{items:[2,7],folder_name:'Chosen',wait_seconds:0,wait:60});is('saves only the chosen items',j.items_saved===2&&j.pages_saved===0&&j.state==='done'&&(!real||fs.readdirSync(F('Chosen')).sort().join()==='Item 002 - next item 2.html,Item 007 - next item 7.html'),S(j));
 j=await call('POST',`/jobs/${l.job}/items`,{items:[2,99]});is('an item that is not there',/no item 99/.test(j.error),S(j));
 j=await call('POST','/save',{url:W+'/next',next_button:'next',folder_name:'By words',wait_seconds:0,wait:60});is('next button by its words',j.pages_saved===4,S(j));
 j=await call('POST','/save',{url:W+'/next',next_selector:l.buttons.find(b=>b.text==='Next').selector,max_pages:2,folder_name:'By selector',wait_seconds:0,wait:60});is('next button by its selector',j.pages_saved===2&&j.can_carry_on===true,S(j));
 const id=j.job;await call('POST','/look',{url:W+'/plain'});
 j=await call('POST',`/jobs/${id}/carry_on`,{max_pages:1,wait:60});is('carries on after its limit, in the same folder',j.pages_saved===3&&j.state==='done'&&/By selector$/.test(j.folder),S(j));
 j=await call('POST',`/jobs/${id}/carry_on`,{max_pages:9,wait:60});is('to the end',j.pages_saved===4&&!j.can_carry_on,S(j));j=await call('POST',`/jobs/${id}/carry_on`);is('nothing left',/nothing left/.test(j.error),S(j));
 j=await call('POST','/save',{url:W+'/next',item_pages:true,item_words:'"item 12"',folder_name:'Words',wait_seconds:0,wait:60});is('only items with the words',j.items_saved===1&&j.items_found===1,S(j));
 j=await call('POST','/save',{url:W+'/nums',folder_name:'Paused',wait_seconds:1});await until(j.job,x=>x.pages_saved>=1);const q=await call('POST','/save',{url:W+'/plain',folder_name:'Queued'});await call('POST',`/jobs/${q.job}/pause`);
 j=await call('POST',`/jobs/${j.job}/pause`);is('pauses',j.state==='paused'&&j.can_carry_on,S(j));await nap(2);const a=(await call('GET','/jobs/'+j.job)).pages_saved;await nap(4);const b=await call('GET','/jobs/'+j.job);is('and stays put',b.pages_saved===a&&b.state==='paused'&&a<5,a+S(b));
 j=await call('POST',`/jobs/${j.job}/carry_on`,{wait:60});is('goes on',j.pages_saved===5&&j.state==='done',S(j));
 let w=await call('GET','/jobs/'+q.job);is('one that was waiting stays paused',w.state==='paused'&&w.pages_saved===0,S(w));w=await call('POST',`/jobs/${q.job}/carry_on`,{wait:60});is('then gets its turn',w.pages_saved===1,S(w));
 j=await call('POST','/save',{url:W+'/nums',folder_name:'Stopped',wait_seconds:1});await until(j.job,x=>x.pages_saved>=2);await call('POST',`/jobs/${j.job}/pause`);j=await call('POST',`/jobs/${j.job}/stop`);is('stops while paused',j.state==='stopped'&&j.can_carry_on,S(j));j=await call('POST',`/jobs/${j.job}/carry_on`,{wait:60});is('carries on after a stop',j.pages_saved===5,S(j));
 j=await call('POST','/save',{url:W+'/plain',main_folder:other,folder_name:'Once',wait:60});is('another folder for one save',j.folder===other+sep+'Once',S(j));
 const was=(await call('GET','/main_folder')).main_folder;j=await call('POST','/main_folder',{folder:other});is('changes the main folder',j.main_folder===other&&(await call('GET','/main_folder')).main_folder===other,S(j));
 j=await call('POST','/save',{url:W+'/plain',folder_name:'Moved',wait:60});is('saves go there',j.folder===other+sep+'Moved',S(j));
 for(const f of ['Saved',sep+'Saved','C:\\Windows\\Temp\\x','Q:\\x'])if(real||f[0]!=='Q'){j=await call('POST','/main_folder',{folder:f});is('not '+f,!!j.error,S(j))}
 j=await call('POST','/main_folder',{folder:was});is('and back',j.main_folder===was,S(j));
};
