const {JSDOM}=require('jsdom');const fs=require('fs');const lib=fs.readFileSync(process.argv[2]||'../src/page.js','utf8');
let ok=0,bad=0;
function load(html,url='https://shop.test/list'){const d=new JSDOM(html,{url,runScripts:'outside-only',pretendToBeVisual:true});d.window.eval("window.CSS={escape:s=>String(s).replace(/[^\\w-]/g,c=>'\\\\'+c)};Element.prototype.scrollIntoView=function(){};");d.window.eval(lib);return d.window}
function t(name,html,want,url){let r;try{r=load(html,url).__pageSaver.find()}catch(e){r={kind:'ERR '+e.message}}
 const good=r.kind===want[0]&&(want[1]===undefined||(want[1][0]==='h'?r.href===want[1]:r.text===want[1]));good?ok++:(bad++,console.log('BAD',name,JSON.stringify(r),'want',want))}
const S='https://shop.test';
t('plain next',`<a href="/list?page=2">Next</a>`,['next',S+'/list?page=2']);
t('books style',`<div><ul class="pager"><li class="current">Page 1 of 50</li><li class="next"><a href="page-2.html">next</a></li></ul></div>`,['next',S+'/page-2.html']);
t('books last page',`<ul class="pager"><li class="previous"><a href="page-49.html">previous</a></li><li class="current">Page 50 of 50</li></ul>`,['none']);
t('quotes style',`<nav><ul class="pager"><li class="next"><a href="/page/2/">Next <span aria-hidden="true">→</span></a></li></ul></nav>`,['next',S+'/page/2/']);
t('bootstrap',`<nav aria-label="Page navigation"><ul class="pagination"><li class="page-item disabled"><a class="page-link" href="#">Previous</a></li><li class="page-item active"><a class="page-link" href="#">1</a></li><li class="page-item"><a class="page-link" href="?page=2">2</a></li><li class="page-item"><a class="page-link" href="?page=2">Next</a></li></ul></nav>`,['next',S+'/list?page=2']);
t('bootstrap last',`<ul class="pagination"><li class="page-item"><a class="page-link" href="?page=1">Previous</a></li><li class="page-item"><a class="page-link" href="?page=1">1</a></li><li class="page-item active"><a class="page-link" href="#">2</a></li><li class="page-item disabled"><a class="page-link" href="#">Next</a></li></ul>`,['end']);
t('numbers only',`<div class="pagination"><span class="current">3</span><a href="?p=1">1</a><a href="?p=2">2</a><a href="?p=4">4</a><a href="?p=5">5</a></div>`,['number',S+'/list?p=4']);
t('numbers only last',`<div class="pagination"><a href="?p=1">1</a><a href="?p=2">2</a><span class="current">3</span></div>`,['end']);
t('numbers from address',`<div class="pages"><a href="?page=1">1</a> <a href="?page=2">2</a> <a href="?page=3">3</a></div>`,['number',S+'/list?page=3'],S+'/list?page=2');
t('unnamed numbers',`<div><b>1</b> <a href="/x/2">2</a> <a href="/x/3">3</a></div>`,['number',S+'/x/2']);
t('arrows',`<div class="pagination"><a href="?page=1">«</a><a href="?page=1">‹</a><span class="active">2</span><a href="?page=3">3</a><a href="?page=3">›</a><a href="?page=9">»</a></div>`,['next',S+'/list?page=3']);
t('aria svg button',`<nav role="navigation" aria-label="pagination"><button aria-label="Go to previous page" disabled><svg></svg></button><button aria-label="Go to next page"><svg></svg></button></nav>`,['next','Go to next page']);
t('aria svg button last',`<nav aria-label="pagination"><button aria-label="Go to previous page"><svg></svg></button><button aria-label="Go to next page" disabled><svg></svg></button></nav>`,['end']);
t('wordpress older',`<nav class="navigation posts-navigation"><div class="nav-links"><div class="nav-previous"><a href="/page/2/">Older posts</a></div></div></nav>`,['next',S+'/page/2/']);
t('wp post nav is not pagination',`<nav class="navigation post-navigation"><div class="nav-links"><div class="nav-next"><a href="/how-to-cook/" rel="next">Next: How to cook rice</a></div></div></nav>`,['none']);
t('carousel next ignored',`<div class="carousel"><a class="carousel-control-next" href="#c" role="button"><span>Next</span></a></div><p>hi</p>`,['none']);
t('carousel plus pager',`<div class="swiper"><button class="swiper-button-next" aria-label="Next slide">›</button></div><div class="pagination"><a href="?page=2" rel="next">Next ›</a></div>`,['next',S+'/list?page=2']);
t('load more',`<div class=list>a</div><button class="btn">Load more</button>`,['more','Load more']);
t('load more count',`<button>Load more (24 more)</button>`,['more']);
t('show 20 more',`<button>Show 20 more results</button>`,['more']);
t('read more ignored',`<p>text <a href="/article">Read more</a></p>`,['none']);
t('filter show more ignored',`<div class="filter-group"><button>Show more</button></div>`,['none']);
t('head link',`<html><head><link rel="next" href="/list?page=2"></head><body>x</body></html>`,['head',S+'/list?page=2']);
t('head link to article ignored',`<html><head><link rel="next" href="/2024/some-post/"></head><body>x</body></html>`,['none']);
t('german',`<div class="paging"><a href="?seite=2">Weiter »</a></div>`,['next',S+'/list?seite=2']);
t('japanese',`<div class="pager"><a href="?p=2">次へ</a></div>`,['next',S+'/list?p=2']);
t('other site next ignored',`<a href="https://ads.example/next">Next</a>`,['none']);
t('subdomain ok',`<a href="https://www2.shop.test/l?page=2">Next</a>`,['next']);
t('hidden next',`<div style="display:none"><a href="?page=2">Next</a></div><p>x</p>`,['next']);
t('hidden next without an address',`<div style="display:none"><a href="#">Next</a></div><p>x</p>`,['none']);
t('google style',`<table id="nav"><tr><td>1</td><td><a aria-label="Page 2" href="/search?start=10">2</a></td><td><a id="pnnext" href="/search?start=10"><span>Next</span></a></td></tr></table>`,['next',S+'/search?start=10']);
t('js button next',`<div class="pagination"><button>1</button><button class="next">Next</button></div>`,['next','Next']);
t('hn more',`<table><tr><td><a class="morelink" rel="next" href="?p=2">More</a></td></tr></table>`,['next',S+'/list?p=2']);
t('gumtree style',`<nav class="page-number-navigation"><span class="page-number-navigation__link--current">1</span><a class="page-number-navigation__link-number" href="/s/page-2/x">2</a><a class="page-number-navigation__link--next" title="Next Page" href="/s/page-2/x"><i></i></a></nav>`,['next',S+'/s/page-2/x']);
t('phpbb',`<div class="pagination">90 posts <ul><li class="active"><span>1</span></li><li><a class="button" href="./v?start=15">2</a></li><li class="arrow next"><a class="button button-icon-only" href="./v?start=15" rel="next"><span class="sr-only">Next</span></a></li></ul></div>`,['next',S+'/v?start=15']);
t('vbulletin arrow',`<div class="pagenav"><td>Page 1 of 5</td> <a href="?page=2">2</a> <a href="?page=3">3</a> <a href="?page=2">&gt;</a> <a href="?page=5">Last »</a></div>`,['next',S+'/list?page=2']);
t('wizard next ignored',`<form class="checkout-wizard"><button>Next</button></form>`,['none']);
t('material ui',`<nav aria-label="pagination navigation"><ul><li><button aria-label="page 1" aria-current="true">1</button></li><li><button aria-label="Go to page 2">2</button></li></ul></nav>`,['number','2']);
// a 1 2 Next row that 1.0 missed, written many ways
const V={
 'spans and links':'<div><span>1</span><a href="/l?page=2">2</a><a href="/l?page=2">Next</a></div>',
 'inside id galleries':'<div id="gallery-list"><div><span>1</span><a href="/l/2">2</a><a href="/l/2">Next</a></div></div>',
 'inside videos':'<div class="videos"><div class="nav"><b>1</b><a href="/l/2.html">2</a><a href="/l/2.html">Next</a></div></div>',
 'inside video wrap, all links':'<div class="video-wrap"><div><a class="sel" href="/l">1</a><a href="/l/2">2</a><a href="/l/2">Next</a></div></div>',
 'player page':'<div id="player"><p><a href="/l/1">1</a><a href="/l/2">2</a><a href="/l/2">Next</a></p></div>',
 'tour page':'<div class="tour"><p><strong>1</strong><a href="/tour/2">2</a><a href="/tour/2">Next</a></p></div>',
 'li with script':'<ul><li class="inactive">1</li><li class="active" style="cursor:pointer">2</li><li class="active" style="cursor:pointer">Next</li></ul>',
 'span onclick':'<div><span>1</span><span onclick="go(2)">2</span><span onclick="go(2)">Next</span></div>',
 'inactive links':'<div class="pages"><a class="active" href="/l">1</a><a class="inactive" href="/l/2">2</a><a class="inactive" href="/l/2">Next</a></div>',
 'same address script':'<div class="pages"><a href="/list">1</a><a href="/list" data-p="2">2</a><a href="/list" data-p="2">Next</a></div>',
 'javascript links':'<div class="gallery"><div><span>1</span><a href="javascript:page(2)">2</a><a href="javascript:page(2)">Next</a></div></div>',
 'hidden behind age box':'<div aria-hidden="true"><div><span>1</span><a href="/l/2">2</a><a href="/l/2">Next</a></div></div><div role="dialog">Are you over 18?</div>',
 'form buttons':'<form><input type="submit" name="p" value="1" disabled><input type="submit" name="p" value="2"><input type="submit" value="Next"></form>',
 'numbers only in gallery':'<div class="gallery"><div><span>1</span><a href="/l/2">2</a><a href="/l/3">3</a></div></div>'};
for(const k in V)t('row, '+k,V[k],[k.startsWith('numbers')?'number':'next']);
t('gallery widget ignored',`<div class="gallery"><button>Next</button></div><p>x</p>`,['none']);
t('slider with numbers ignored',`<div class="slick-slider"><button>1</button><button>2</button><button>3</button><button>Next</button></div>`,['none']);
// wider net
const L=(n,h,w,u)=>t(n,h,w,u);
L('next 20',`<a href="?start=20">Next 20</a>`,['next',S+'/list?start=20']);L('next 20 results',`<p><a href="/r/2">Next 20 results »</a></p>`,['next']);L('view next page',`<a href="/r/2">View next page</a>`,['next']);L('next with count',`<a href="/r/2">Next (2 of 9)</a>`,['next']);
L('spanish with number',`<a href="/r/2">Siguiente 10</a>`,['next']);L('next video is not a page',`<a href="/v/88">Next video</a>`,['none']);
L('picture button',`<p><a href="list2.php?page=2"><img src="/img/next.gif"></a></p>`,['next']);L('arrow picture in row',`<div><b>1</b><a href="/2">2</a><a href="/2"><img src="arrow_right.png"></a></div>`,['next']);L('image input',`<form class="pager"><input type="image" src="btn_next.gif"></form>`,['next']);
L('icon font',`<div class="pagination"><a href="/l/2"><i class="fa fa-chevron-right"></i></a></div>`,['next']);L('svg sprite',`<ul class="pagination"><li><a href="/l/2"><svg><use href="/s.svg#arrow-right"></use></svg></a></li></ul>`,['next']);L('css arrow only',`<a class="btn arrow-right" href="?page=2"></a>`,['next']);
L('bracket numbers',`<p>[1] <a href="/l/2">[2]</a> <a href="/l/3">[3]</a></p>`,['number',S+'/l/2']);L('zero numbers',`<p><b>01</b> <a href="/l/2">02</a> <a href="/l/3">03</a></p>`,['number',S+'/l/2']);L('page words',`<p><b>Page 1</b> <a href="/l/2">Page 2</a> <a href="/l/3">Page 3</a></p>`,['number',S+'/l/2']);
L('dots only',`<nav class="pagination"><button aria-label="Page 1" aria-current="page"></button><button aria-label="Page 2"></button></nav>`,['number']);
L('ranges',`<p>1-20 <a href="?o=20">21-40</a> <a href="?o=40">41-60</a></p>`,['number',S+'/list?o=20']);L('ranges middle',`<p><a href="?o=0">1-20</a> 21-40 <a href="?o=40">41-60</a></p>`,['number',S+'/list?o=40']);
L('ellipsis block',`<table><tr class="pager"><td><a href="#">8</a></td><td><a href="#">9</a></td><td><span>10</span></td><td><a href="javascript:__doPostBack('g','Page$11')">...</a></td></tr></table>`,['number','…']);
L('odd colour is current',`<p><a href="/l/1" style="color:blue">1</a><a href="/l/2" style="color:red">2</a><a href="/l/3" style="color:blue">3</a><a href="/l/4" style="color:blue">4</a></p>`,['number',S+'/l/3']);L('own address is current',`<p><a href="/l/1">1</a><a href="/l/2">2</a><a href="/l/3">3</a></p>`,['number',S+'/l/3'],S+'/l/2');
L('drop-down',`<form>Page <select name="page"><option selected>1</option><option>2</option><option>3</option></select></form>`,['pick']);L('drop-down last',`<form>Page <select name="page"><option>1</option><option selected>2</option></select></form>`,['end']);L('quantity is not pages',`<form>Quantity <select name="qty"><option>1</option><option>2</option></select></form>`,['none']);
L('page box',`<form>Page <input type="text" name="page" value="3"> of 12 <button>Go</button></form>`,['pick']);L('page box last',`<form>Page <input type="text" name="page" value="12"> of 12</form>`,['end']);
L('more link to page 2',`<a href="?page=2">More stories</a>`,['next',S+'/list?page=2']);L('load more link',`<a class="load-more" href="/list?page=2">Load more</a>`,['next',S+'/list?page=2']);
L('only the address knows',`<p>x</p><a href="/list?page=4">keep reading</a>`,['head',S+'/list?page=4'],S+'/list?page=3');L('count the address up',`<p>just a list</p>`,['guess',S+'/cat/page/6/'],S+'/cat/page/5/');L('hidden page 2 link',`<div style="display:none"><a href="/list?page=2">x</a></div>`,['head',S+'/list?page=2']);
L('article with a year',`<p>words</p><a href="/2024/05/other">Other</a>`,['none'],S+'/2024/05/post');L('polish',`<div><b>1</b><a href="?strona=2">2</a><a href="?strona=2">następna</a></div>`,['next']);L('image map',`<map><area href="?page=2" alt="Next page" title="Next page"></map>`,['next']);
{const w=load(`<iframe></iframe>`);w.document.querySelector('iframe').contentDocument.body.innerHTML='<a href="/l/2">Next</a>';const r=w.__pageSaver.find();r.kind==='next'?ok++:(bad++,console.log('BAD frame',r))}
{const w=load(`<div class=pagination><a href="#">Next</a></div><p>[1] <a href="/l/2">[2]</a></p>`),p=w.__pageSaver;p.find();p.dud();const r=p.find();r.kind==='number'?ok++:(bad++,console.log('BAD second choice',r))}
{const p=load('<p>x</p>',S+'/l?page=7').__pageSaver;p.at()===7&&load('<div class=pagination><a href="/1">1</a><b>2</b></div>').__pageSaver.at()===2&&load('<p>x</p>').__pageSaver.at()===1?ok++:(bad++,console.log('BAD at'))}
// address numbers
const P=load('').__pageSaver;
function a(u,tpl,n){const r=P.addressNumber(u);(r&&r.template===tpl&&r.n===n)?ok++:(bad++,console.log('BAD addr',u,r))}
a('https://x.y/a?page=3&s=1','https://x.y/a?page={page}&s=1',3);a('https://x.y/blog/page/4/','https://x.y/blog/page/{page}/',4);a('https://x.y/catalogue/page-7.html','https://x.y/catalogue/page-{page}.html',7);a('https://x.y/s?start=20','https://x.y/s?start={page}',20);
P.addressNumber('https://x.y/2024/05/post')===null?ok++:(bad++,console.log('BAD date taken as page'));
let w=load(`<div class=pagination><a href="?start=0">1</a><a href="?start=10">2</a><a href="?start=20">3</a><a href="?start=90">Last</a></div>`,S+'/s?start=10');let ap=w.__pageSaver.addressPattern();(ap&&ap.step===10&&ap.from===10&&ap.to===90)?ok++:(bad++,console.log('BAD pattern',ap));
w=load(`<div class=pagination><b>1</b><a href="/b/page/2/">2</a><a href="/b/page/12/">12</a></div>`,S+'/b/');ap=w.__pageSaver.addressPattern();(ap&&ap.step===1&&ap.from===1&&ap.to===12&&ap.template===S+'/b/page/{page}/')?ok++:(bad++,console.log('BAD pattern2',ap));
w=load(`<ul><li>a</li></ul><a href="?p=2">Next</a>`);ap=w.__pageSaver.addressPattern();(ap&&ap.from===1&&ap.to===2&&ap.template===S+'/list?p={page}')?ok++:(bad++,console.log('BAD pattern3',ap));
// pick
w=load(`<div class="wrap"><div class="foo"><a class="arrow-link" href="?page=2">Forward</a></div></div>`);w.__pageSaver.pick(true);w.document.querySelector('.arrow-link').dispatchEvent(new w.MouseEvent('click',{bubbles:true,cancelable:true}));let d=w.__pageSaver.takePicked();let w2=load(`<div class="wrap"><div class="foo"><a class="arrow-link" href="?page=1">Back</a><a class="arrow-link" href="?page=3">Forward</a></div></div>`,S+'/list?page=2');let r=w2.__pageSaver.findPicked(d);(r.href===S+'/list?page=3')?ok++:(bad++,console.log('BAD pick',d,r));
r=load(`<div class="wrap"><div class="foo"><a class="arrow-link" href="?page=1">Back</a></div></div>`).__pageSaver.findPicked(d);r.kind==='end'?ok++:(bad++,console.log('BAD pick end',r));
// blocks
function b(h,want){const r=load(h).__pageSaver.block();r===want?ok++:(bad++,console.log('BAD block',r,want,h.slice(0,80)))}
b('<title>Just a moment...</title><p>x</p>','human');b('<form><input name=u><input type=password></form>','signin');b('<p>'+'shop text '.repeat(400)+'</p><div class="g-recaptcha"></div>','');b('<h1>Verify you are human</h1>','human');b('<p>hello</p>','');
{const P=load(`<nav><a href="/about">About us</a></nav><button id="ok">OK</button><div class="pagination"><a class="fwd" href="?page=2"><svg></svg></a><a class="old" href="?page=2">Older things</a></div>`).__pageSaver;
 const b=P.buttons(),is=(n,g,m)=>{g?ok++:(bad++,console.log('BAD',n,JSON.stringify(m)))};
 is('buttons, pager first',b[0].text==='Older things'&&b[1].text==='OK'&&b[2].text==='About us',b);
 {const u=load('<div><header><a href="/">Home</a></header><p><b>1</b><a href="/l/2">2</a><a href="/l/3">3</a><a href="/l/2">Next</a></p></div>').__pageSaver.buttons();is('numbers before the menu',u.map(x=>x.text).join()==='2,3,Next,Home',u)}
 const by=(path,text)=>P.findPicked({path,text,hint:text,rel:'',css:path!==''});
 is('by words',by('','older things').href===S+'/list?page=2',by('','older things'));is('by selector',by('a.fwd','').kind==='next',by('a.fwd',''));is('its own selector',by(b[0].selector,'').kind==='next',b[0]);
 {const Q=load('<div class="p"><a class="b" href="?page=1">Previous</a><a class="b" href="?page=3">Next</a><a class="b" href="?page=9">Last</a></div>').__pageSaver,q=Q.findPicked({path:'a.b',text:'',hint:'',rel:'',css:true});is('next among alikes',q.href===S+'/list?page=3',q)}
 is('selector that matches nothing',by('.nope','').kind==='end',0);is('bad selector',by('a[','').kind==='end',0)}
console.log(ok+' pass, '+bad+' fail');process.exit(bad?1:0);
