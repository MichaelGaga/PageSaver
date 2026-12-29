// The side panel against the drawing it was made from: where each thing is, and whether its words fit in Windows' own font.
// All numbers are from the drawing: x and y from the panel's top left corner, then width and height.
const drawn={'API and AI':[105,12,100,38],Guide:[215,12,72,38],Save:[20,74,82,38],Queue:[108,74,83,38],"What's new":[197,74,115,38],Search:[318,74,82,38],HTML:[20,175],PDF:[150,175],Picture:[280,175],"Every item's page":[20,237],'Excel list':[246,237],
 'Find it for me':[20,324],"I'll point at the button":[20,375],'Page numbers in the address':[20,407],'Just save this page':[20,439],Change:[318,594,82,38],'New folder each time':[20,644],'Start saving':[20,778,380,50],'Close to tray':[20,850],Portable:[153,850],Quit:[339,842,61,38]};
// size, bold, room, words
const words=[[14,1,84,'API and AI'],[14,1,56,'Guide'],[14,1,87,'Version 2.99'],[14,1,66,'Save'],[14,1,67,'Queue'],[14,1,99,"What's new"],[14,1,70,'Search','Change','Show me','Cancel','Point'],[14,1,45,'Quit'],[14,1,62,'Reload'],[18,1,364,"Check the page that's open"],
 [15,1,224,'Save something else','Open the first page'],[15,1,118,'First page','Carry on'],[15,1,104,'Excel list'],[15,1,90,'Folder'],[15,1,169,'Stop checking','Make a new key'],[16,1,346,'Getting to the next page','Web addresses, one on each line'],[24,1,380,'24 pages and 480 items saved'],
 [15,0,178,"Every item's page"],[15,0,122,'Excel list'],[15,0,258,"I'll point at the button"],[15,0,94,'Close to tray'],[15,0,88,'Portable'],[15,0,153,'Every 6 hours'],[13,0,120,'Stop after pages','Stop after items'],[13,0,68,'Wait (sec)','Count by'],[13,0,82,'Most items'],
 [13,0,348,"Open a page and I'll look.",'Open a page first, then press Point.','Only the page you see is saved.',"No page buttons. Pick I'll point at the button.",'The page number goes where you put #.'],[13,0,240,'Found the Next button.','Found page numbers. The next one is 12.','Press Point, then click the button.','Now click the Next button on the page.',"Your button isn't on this page.",'Found Load more, saved as one page.']];
module.exports=async({ps,press,is,shot})=>{
 const at={};for(const m of press('no such button').matchAll(/> ([^;>]+?) (-?\d+),(-?\d+),(\d+),(\d+)(?:;|$)/g))at[m[1]]=m.slice(2).map(Number);
 const a=at['API and AI'],q=at.Quit,b=at['Start saving'];if(!a||!q||!b)return is('side panel is there',0,JSON.stringify(at));
 const s=b[2]/380,X=b[0]-20*s,Y=a[1]-12*s,whole=Math.abs((q[1]-Y)/s-842)<2,off=[];
 for(const[n,d]of Object.entries(drawn)){const r=at[n];if(!r){off.push(n+' is missing');continue}const g=[(r[0]-X)/s,(r[1]-Y)/s,r[2]/s,r[3]/s];d.forEach((v,i)=>{if((i!==1||whole)&&Math.abs(v-g[i])>1.5)off.push(n+' '+'xywh'[i]+' '+g[i].toFixed(1)+' not '+v)})}
 console.log('     drawn at '+s.toFixed(2)+', '+(whole?'full height':'low window')+', on '+ps("Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.Screen]::PrimaryScreen.Bounds.Size.ToString()").stdout.trim());
 is('side panel is as drawn',!off.length,off.join('; '));is('nothing falls off it',Object.keys(drawn).every(n=>at[n]&&at[n][1]+at[n][3]<=q[1]+q[3]+1));
 const list=words.flatMap(([z,b,w,...t])=>t.map(x=>`@(${z},${b},${w},'${x.replace(/'/g,"''")}')`)).join(',');
 let r=ps(`Add-Type -AssemblyName System.Windows.Forms,System.Drawing;foreach($t in @(${list})){$n=if($t[1]){'Segoe UI Semibold'}else{'Segoe UI'};$f=New-Object Drawing.Font $n,$t[0],([Drawing.FontStyle]::Regular),([Drawing.GraphicsUnit]::Pixel);$w=[Windows.Forms.TextRenderer]::MeasureText($t[3],$f,[Drawing.Size]::Empty,[Windows.Forms.TextFormatFlags]::NoPadding).Width;if($w -gt $t[2] -or $f.Name -ne $n){$t[3]+' '+$w+' in '+$t[2]+' '+$f.Name}}`);
 is('all words fit in Segoe UI',!r.stdout.trim()&&!r.stderr.trim(),(r.stdout+r.stderr).trim().replace(/\s*[\r\n]+/g,', '));
 const near=c=>x=>[0,2,4].every(i=>Math.abs(parseInt(c.substr(i,2),16)-parseInt(x.substr(i+2,2),16))<6);
 // the thin line has to be there on all four sides
 const c=at.Change,p=[[c[0],c[1]+c[3]/2],[c[0]+c[2]-1,c[1]+c[3]/2],[c[0]+c[2]/2,c[1]],[c[0]+c[2]/2,c[1]+c[3]-1],[c[0]+c[2]/2,c[1]+4*s],[c[0],c[1]]].map(v=>v.map(Math.floor));
 r=ps(`Add-Type -AssemblyName System.Drawing;$b=New-Object Drawing.Bitmap 1,1;$g=[Drawing.Graphics]::FromImage($b);foreach($p in @(${p.map(v=>`@(${v})`)})){$g.CopyFromScreen($p[0],$p[1],0,0,$b.Size);$b.GetPixel(0,0).Name}`).stdout.trim().split(/\s+/);
 is('buttons have a thin line all round',r.length===6&&r.slice(0,4).every(near('74b2a2'))&&near('8fdcc8')(r[4])&&!near('74b2a2')(r[5]),r.join(' '));
};
