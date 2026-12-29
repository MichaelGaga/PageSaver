// Runs inside the web page: finds the way to the next page, reads what is on the page, scrolls it, and spots human checks.
(function () {
  if (window.__pageSaver) return;
  var P = {}, target = null, picking = null;
  Object.defineProperty(window, '__pageSaver', { value: P, enumerable: false });

  // ---------------------------------------------------------------- words sites use
  var NEXT = ['next', 'next page', 'next results', 'go to next page', 'go to the next page', 'next set of results', 'older', 'older posts', 'older entries', 'older articles',
    'weiter', 'nächste', 'nächste seite', 'suivant', 'suivante', 'page suivante', 'siguiente', 'página siguiente', 'próximo', 'próxima', 'próxima página', 'seguinte',
    'successivo', 'successiva', 'pagina successiva', 'avanti', 'volgende', 'volgende pagina', 'nästa', 'nästa sida', 'neste', 'neste side', 'næste', 'seuraava',
    'następna', 'następny', 'další', 'ďalšia', 'következő', 'următoarea', 'sonraki', 'επόμενη', 'следующая', 'далее', 'вперед', 'наступна', 'berikutnya', 'selanjutnya',
    'tiếp', 'trang sau', 'ถัดไป', 'próxima página', 'próxima pagina', 'pagina siguiente', 'prossima', 'prossima pagina', 'pagina următoare', 'înainte', 'eteenpäin', 'edasi', 'järgmine', 'nākamā', 'kitas', 'toliau', 'sledeća', 'sljedeća', 'naslednja', 'напред', 'следваща', 'seterusnya', 'lanjut', 'ileri', 'بعدی', 'forward', 'forwards', 'onward', 'continue to next page', 'nxt', 'next >', 'older topics', 'older threads', 'older comments', 'older items', 'older results', 'previous posts', '下一頁 >', '后一页', '後頁', '翌ページ', '下一页', '下一頁', '下页', '次へ', '次のページ', '次', '다음', '다음 페이지', 'التالي', 'הבא', 'अगला'];
  var MORE = ['load more', 'view more results', 'show more results', 'more results', 'see more results', 'load more results', 'load more posts', 'load more products',
    'load more articles', 'load more items', 'show more products', 'view more products', 'load next page', 'mehr laden', 'mehr anzeigen', 'charger plus', 'afficher plus', 'voir plus', 'cargar más', 'ver más resultados',
    'carregar mais', 'carica altro', 'meer laden', 'もっと見る', '加载更多', '더보기', 'загрузить еще', 'показать еще', 'показать ещё'];
  var WEAK_MORE = ['show more', 'view more', 'see more', 'more', 'more posts', 'more articles', 'more products', 'more stories', 'more news'];
  // "Next 20", "View next page", "Next set of results (2 of 9)"
  var NEXTISH = /^(?:(?:view|show|see|go to|go|get|load|turn to) )?(?:the )?(?:next|older|following) ?\d* ?(?:page|pages|results?|items|posts|entries|set|sets|products|listings|galleries|photos|pictures|videos|images|topics|threads|ads|jobs|records|rows|articles|stories|batch|part|chapter|screen|set of results)?(?: ?\(?\d+(?: ?(?:of|\/|-|–) ?\d+)?\)?)?$/;
  var NEXT_FILE = /(^|[-_\/.#])(next|nxt|arrow[-_]?r(ight)?|right[-_]?arrow|chevron[-_]?right|caret[-_]?right|angle[-_]?right|fwd|forward|pg[-_]?next)([-_.\d#]|$)/i;
  var NEXT_NAME = /(^|[-_\s])(next|nextpage|next-page|btnnext|nextbtn|nextlink|pagenext|arrow-?right|right-?arrow|chevron-?right|angle-?right|caret-?right|icon-?right|fa-forward)([-_\s]|$)/i;
  var isNext = {}, isMore = {}, isWeakMore = {};
  NEXT.forEach(function (w) { isNext[w] = 1; }); MORE.forEach(function (w) { isMore[w] = 1; }); WEAK_MORE.forEach(function (w) { isWeakMore[w] = 1; });
  var ARROW = /^[\s]*(›|»|→|>|>>|❯|▶|►|⟩|⇒|➔|➜|chevron_right|navigate_next|arrow_forward|keyboard_arrow_right|arrow_right)[\s]*$/;
  var LAST = /^(last|last page|»»|>>\||>\||⏭|letzte|dernier|última|ultima)$/i;
  var PAGER = /(^|[-_\s])(pagination|paginator|paginate|paging|pager|pagenav|page-?nav(igation)?|page-?numbers|page-?links|nav-?links|wp-pagenavi|posts-navigation|results-?nav)/i;
  var NOT_PAGER = /(carousel|slider|slick|swiper|lightbox|calendar|datepicker|testimonial|splide|glide|flickity|stepper|wizard|post-navigation|nav-single|breadcrumb)/i;
  var MAYBE_NOT = /(gallery|galleries|video|player|(^|[-_\s])tour([-_\s]|$))/i;   // a photo viewer's Next, or just a site full of galleries
  var ROW_WORD = /^(\[?\d{1,6}\]?|\d{1,6}[-–—]\d{1,6}|page|of|first|last|prev|previous|back|next|next page|previous page|newer|older|[‹›«»<>→←❮❯|.…·\[\]()-]+)$/i;

  // ---------------------------------------------------------------- small helpers
  function norm(s) { return (s || '').replace(/[\s\u00a0]+/g, ' ').trim(); }
  function bare(s) { return norm(s).toLowerCase().replace(/^[\s›»→>❯▶►⟩«‹<←❮|·:.()\[\]-]+|[\s›»→>❯▶►⟩«‹<←❮|·:.()\[\]-]+$/g, '').replace(/\.{2,}|…/g, '').trim(); }
  function layout() { return document.body && document.body.getBoundingClientRect().width > 0; }
  function names(e) { return ((e.getAttribute && e.getAttribute('class')) || '') + ' ' + (e.id || '') + ' ' + ((e.getAttribute && (e.getAttribute('aria-label') || '') + ' ' + (e.getAttribute('data-testid') || '') + ' ' + (e.getAttribute('data-test') || '')) || ''); }
  function parent(e) { return e.parentElement || (e.getRootNode && e.getRootNode().host) || null; }
  function up(e, n, test) { for (var i = 0; e && i <= n; i++, e = parent(e)) if (e.nodeType === 1 && test(e)) return e; return null; }
  function inside(f) { try { return f.contentDocument && f.contentDocument.body ? f.contentDocument : null; } catch (x) { return null; } }   // another site's frame stays closed
  function all(selector) {   // also looks inside open shadow roots
    var out = [];
    (function walk(root) {
      root.querySelectorAll(selector).forEach(function (e) { out.push(e); });
      root.querySelectorAll('*').forEach(function (e) {
        if (e.shadowRoot) walk(e.shadowRoot);
        else if (e.tagName === 'IFRAME' || e.tagName === 'FRAME') { var d = inside(e); if (d) walk(d); }
      });
    })(document);
    return out;
  }
  function visible(e) {
    for (var x = e; x; x = parent(x)) {
      var c = getComputedStyle(x);
      if (c.display === 'none' || (x === e && c.visibility === 'hidden') || (x === e && c.pointerEvents === 'none')) return false;
      if (x.hasAttribute('hidden')) return false;
    }
    if (!layout()) return true;
    var r = e.getBoundingClientRect();
    if (r.width > 1 && r.height > 1) return true;
    return Array.prototype.some.call(e.children, function (k) { var q = k.getBoundingClientRect(); return q.width > 1 && q.height > 1; }) || e.tagName === 'AREA';
  }
  function off(e) {   // greyed out, so there is no next page
    if (e.disabled || e.getAttribute('aria-disabled') === 'true') return true;
    var h = link(e), leads = h && noHash(h) !== noHash(location.href) || e.getAttribute('onclick') || !e.matches(CLICK);
    var own = leads ? /(^|[-_\s])(disabled|is-disabled|unavailable)([-_\s]|$)/i : /(^|[-_\s])(disabled|is-disabled|inactive|unavailable)([-_\s]|$)/i;   // some sites call every page but this one inactive
    return !!up(e, 1, function (x) { return (x === e || x.tagName === 'LI' || x.tagName === 'SPAN') && (own.test(x.getAttribute('class') || '') || x.getAttribute('aria-disabled') === 'true'); });
  }
  function label(e) {
    var t = norm(e.innerText === undefined ? e.textContent : e.innerText);
    if (!t && e.value && e.tagName === 'INPUT') t = norm(e.value);
    return t;
  }
  function hints(e) {   // names given for screen readers, tooltips and pictures
    var out = [e.getAttribute('aria-label'), e.getAttribute('title')];
    e.querySelectorAll('img[alt],svg title,[aria-label],[title]').forEach(function (x) { out.push(x.getAttribute('alt') || x.getAttribute('aria-label') || x.getAttribute('title') || x.textContent); });
    return out.map(norm).filter(Boolean);
  }
  function link(e) {
    var a = e.tagName === 'A' || e.tagName === 'AREA' ? e : e.closest && e.closest('a[href]');
    if (!a || !a.getAttribute('href')) return '';
    var h = a.href && a.href.baseVal !== undefined ? '' : a.href;
    return /^https?:/i.test(h) ? h : '';
  }
  function noHash(u) { return (u || '').split('#')[0]; }
  function site(host) { var p = host.split('.'); var n = p.length > 2 && p[p.length - 2].length <= 3 && p[p.length - 1].length === 2 ? 3 : 2; return p.slice(-n).join('.'); }
  function otherSite(h) { try { return !!h && site(new URL(h).hostname) !== site(location.hostname); } catch (x) { return true; } }
  function number(e) {
    var t = label(e), m = /^[\[(<«|\s-]*(?:(?:page|pg\.?|p\.?|seite|página|pagina|sida|strona)\s*)?#?0*(\d{1,6})(?:\s*(?:of|\/)\s*\d+)?[\])>»|\s.-]*$/i.exec(t.replace(/[,.\s](?=\d{3}\b)/g, ''));
    if (!m && !t && e.getAttribute) m = /^(?:go to |goto |jump to )?page (\d{1,6})$/i.exec(norm(e.getAttribute('aria-label') || e.getAttribute('title') || ''));
    return m ? +m[1] : 0;
  }
  /// A short row that holds nothing but page numbers and words like Next, such as 1 2 Next.
  function row(x) {
    if ((x.textContent || '').length > 400) return false;
    var w = document.createTreeWalker(x, 4), t, n = 0;
    while ((t = w.nextNode())) {
      var words = norm(t.nodeValue);
      if (!words || t.parentElement && /^(SCRIPT|STYLE)$/.test(t.parentElement.tagName)) continue;
      if (!ROW_WORD.test(words) && !words.split(' ').every(function (k) { return ROW_WORD.test(k); })) return false;
      if (/\d/.test(words)) n++;
    }
    return n >= 2;
  }
  /// Everything you can press, also plain words that a script made pressable.
  function pressable(root) {
    var list = root ? Array.prototype.slice.call(root.querySelectorAll(CLICK)) : all(CLICK);
    var plain = root ? Array.prototype.slice.call(root.querySelectorAll('li,span,div,td,b,strong,p,i,em,label')) : all('li,span,div,td,b,strong,p,i,em,label');
    plain.forEach(function (e) {
      var t = e.textContent; if (!t || t.length > 24) return;
      t = norm(t); if (!t || !(/^[\[(]?\d{1,6}[\])]?$/.test(t) || NEXTISH.test(bare(t)) || ARROW.test(t) || isNext[bare(t)] || isMore[bare(t)])) return;
      if (e.closest(CLICK) || e.querySelector(CLICK)) return;
      if (e.hasAttribute('onclick') || getComputedStyle(e).cursor === 'pointer' && !(e.parentElement && e.parentElement.textContent === e.textContent && getComputedStyle(e.parentElement).cursor === 'pointer')) list.push(e);
    });
    return list;
  }
  function pagerOf(e) {
    var named = up(e, 6, function (x) { return PAGER.test(names(x)); });
    if (named) return named;
    return up(e, 4, function (x) {   // no name, but it holds a row of page numbers
      if (x === document.body) return false;
      var n = 0; x.querySelectorAll('a,button').forEach(function (b) { if (number(b)) n++; });
      return n >= 2 || row(x);
    });
  }
  var CLICK = 'a,area,button,input[type=button],input[type=submit],input[type=image],[role=button],[role=link]';

  // ---------------------------------------------------------------- finding the way on
  function findNext() {
    var best = null, ended = null;
    pressable().forEach(function (e) {
      if (e.closest && e.closest('[data-page-saver]')) return;
      var text = label(e), score = 0, words = bare(text), rel = ' ' + (e.getAttribute('rel') || '').toLowerCase() + ' ';
      if (text.length > 60 && rel.indexOf(' next ') < 0) return;
      var pager = null, inPager = function () { return pager || (pager = pagerOf(e)); };
      var href = link(e), leads = href && noHash(href) !== noHash(location.href), counted = leads && P.addressNumber(noHash(href));
      var here = P.addressNumber(noHash(location.href)), onward = counted && counted.n > (here ? here.n : counted.step ? 1 : 0);   // its address holds a later page number
      if (isNext[words] || isNext[words.replace(/[\d\s()\/]+$/, '')]) score = 60;
      else if (NEXTISH.test(words)) score = 58;
      else if (ARROW.test(text)) score = inPager() || onward ? 45 : 0;
      else if (/^(next|older)\b/.test(words) && words.length <= 30 && !/[:]/.test(text)) score = inPager() || onward ? 45 : 25;
      else if ((isMore[words] || isWeakMore[words] || /^more\b.{0,20}$/.test(words)) && onward) score = 50;   // a More link that opens page 2
      if (score < 60 && words.length <= 30) {
        hints(e).forEach(function (h) { var b = bare(h); if (isNext[b] || NEXTISH.test(b)) score = Math.max(score, 58); });
      }
      if (!score && !words) {   // only a picture or an icon
        var pic = e.tagName === 'INPUT' ? e : e.querySelector('img,use') || e.querySelector('svg,i,span');
        var file = pic ? (pic.getAttribute('src') || pic.getAttribute('href') || pic.getAttribute('xlink:href') || pic.getAttribute('data-src') || '').split('?')[0].split('/').pop() : '';
        if (NEXT_FILE.test(file) || pic && NEXT_NAME.test(names(pic))) score = inPager() || onward ? 45 : 0;
      }
      if (rel.indexOf(' next ') >= 0) score += score ? 25 : inPager() ? 50 : 30;
      if (!score && !words && NEXT_NAME.test(names(e)) && (inPager() || onward)) score = 42;
      if (!score || LAST.test(words)) return;
      if (inPager()) score += 25;
      if (/(^|[-_\s])next([-_\s]|$)/i.test(names(e))) score += 5;
      if (text === '»' || text === '>>') score -= 5;   // may mean the last page when › is there too
      var named = pager && PAGER.test(names(pager));
      if (rel.indexOf(' next ') < 0 && !named && !(pager && leads) && up(e, 6, function (x) { return NOT_PAGER.test(names(x)); })) score -= 50;
      else if (!pager && !leads && up(e, 6, function (x) { return MAYBE_NOT.test(names(x)); })) score -= 50;
      else if (up(e, 4, function (x) { return /(post-navigation|nav-single)/i.test(names(x)); })) score -= 50;   // next article, not next page
      if (otherSite(href)) return;
      if (rel.indexOf(' next ') >= 0 && counted) score += 20;
      if (score < 40 || duds.indexOf(key(e)) >= 0) return;
      if (!visible(e)) { if (!onward) return; score -= 25; }   // hidden, but it holds the next page's address
      if (score < 30) return;
      if (href && !leads && href.indexOf('#') < 0 && !e.getAttribute('onclick')) score -= 10;   // links to this same address: a script may take over, and if not the run notices
      if (off(e)) {
        if (!ended || score > ended.score) ended = { score: score, e: e };
        return;
      }
      if (!best || score > best.score) best = { score: score, e: e, href: href, text: text || hints(e)[0] || 'Next' };
    });
    if (best && ended && ended.score > best.score + 15) best = null;
    return { best: best, ended: !!ended };
  }
  var MARK = /(^|[-_\s])(active|current|selected|is-active|is-current|on|cur|curr|sel|here|now|thispage|this-page|this|pageon|highlight|highlighted|chosen|pressed)([-_\s]|$)/i;
  function currentOf(box) {
    var marked = [], plain = null, own = null, looks = {}, u = P.addressNumber(noHash(location.href));
    box.querySelectorAll('a,button,span,li,strong,b,em,i,u,font,div,td,input,label,[aria-current]').forEach(function (e) {
      var n = number(e); if (!n) return;
      var m = e.getAttribute('aria-current') && e.getAttribute('aria-current') !== 'false' || MARK.test(e.getAttribute('class') || '') || e.getAttribute('aria-selected') === 'true' || e.getAttribute('aria-pressed') === 'true';
      if (m && marked.indexOf(n) < 0) marked.push(n);
      var press = e.closest('a[href],button,input,[onclick]') || e.querySelector('a[href],button,input,[onclick]');
      if (!plain && !press && getComputedStyle(e).cursor !== 'pointer') plain = n;
      if (!own && link(e) && link(e) === noHash(location.href)) own = n;
      if (!own && e.disabled) own = n;
      if (!e.children.length) { var c = getComputedStyle(e), k = [c.color, c.backgroundColor, c.fontWeight, c.borderTopColor, c.textDecorationLine].join('|'); (looks[k] = looks[k] || []).indexOf(n) < 0 && looks[k].push(n); }
    });
    if (marked.length === 1) return marked[0];
    if (plain) return plain;
    if (u && u.step) return u.n;
    if (own) return own;
    var kinds = Object.keys(looks), odd = kinds.filter(function (k) { return looks[k].length === 1; });   // the one that's drawn differently
    if (kinds.length === 2 && odd.length === 1) return looks[odd[0]][0];
    return 1;
  }
  var RANGE = /^\[?(\d{1,6})\s*(?:-|–|—|to)\s*(\d{1,6})\]?$/;
  var duds = [];   // things that were tried on this page and led nowhere
  function key(e) { return e.tagName + '|' + label(e) + '|' + link(e) + '|' + names(e); }
  P.dud = function () { if (target) duds.push(key(target)); return duds.length; };

  /// A drop-down of pages, or a box with the page number in it.
  function findPicker() {
    var best = null;
    all('select').forEach(function (e) {
      if (best || e.disabled || e.multiple || e.options.length < 2 || !visible(e)) return;
      var nums = Array.prototype.map.call(e.options, function (o) { var m = /^(?:page\s*)?(\d+)(?:\s*(?:of|\/)\s*\d+)?$/i.exec(norm(o.textContent)); return m ? +m[1] : 0; });
      for (var i = 1; i < nums.length; i++) if (!nums[i] || nums[i] !== nums[i - 1] + 1) return;
      var said = /page\s*\d/i.test(e.options[0].textContent) || /(^|[-_\s\[])(page|pages|pg|pageno|pagenum|goto|jump|paging)([-_\s\]]|$)/i.test(names(e) + ' ' + (e.getAttribute('name') || '')) || /\bpage\b/i.test(norm((e.parentElement || e).textContent).replace(/\d+/g, '').slice(0, 60)) || up(e, 4, function (x) { return PAGER.test(names(x)); });
      if (said && nums[0] === 1 && !/(qty|quantity|per[-_]?page|size|day|month)/i.test(names(e) + (e.getAttribute('name') || ''))) best = { e: e, text: 'the page list', last: e.selectedIndex >= e.options.length - 1 };
    });
    if (best) return best;
    all('input[type=text],input[type=number],input[type=tel],input:not([type])').forEach(function (e) {
      if (best || e.disabled || e.readOnly || !/^\d{1,5}$/.test(e.value) || !visible(e)) return;
      var near = norm(((e.closest('form,li,p,td,nav') || e.parentElement || e).textContent || '')), m = /(?:of|\/)\s*(\d{1,6})\b/i.exec(near);
      if (!m || near.length > 200 || !(/page/i.test(near) || PAGER.test(names(e)) || /page/i.test(names(e) + (e.getAttribute('name') || '')) || pagerOf(e))) return;
      best = { e: e, text: 'the page box', last: +e.value >= +m[1] };
    });
    return best;
  }
  /// A link anywhere on the page, even a hidden one, whose address is this address with the next page number.
  function findAddress() {
    var here = P.addressNumber(noHash(location.href)), path = location.pathname.replace(/\/$/, ''), best = null;
    all('a[href],link[href]').forEach(function (a) {
      var h = noHash(a.href), n; if (best || !/^https?:/.test(h) || otherSite(h) || !(n = P.addressNumber(h))) return;
      if (a.tagName === 'LINK' && !/(next|prefetch|prerender)/i.test(a.rel)) return;
      if (here ? n.template === here.template && here.step && n.n === here.n + 1 : n.step && n.n === 2 && a.closest('header,nav,footer') === null && samePath(n.template, path)) best = h;
    });
    return best;
  }
  function samePath(template, path) { try { var u = new URL(template.replace('{page}', '')); return u.pathname.replace(/\/(page|p|pages|seite|pagina)?[\/-]*(\.html?)?$/i, '') === path.replace(/\.html?$/i, '') || u.pathname.replace(/\/$/, '') === path; } catch (x) { return false; } }

  function findNumber() {
    var boxes = [], best = null;
    pressable().forEach(function (e) { if ((number(e) || RANGE.test(label(e))) && visible(e)) { var b = pagerOf(e); if (b && boxes.indexOf(b) < 0) boxes.push(b); } });
    boxes.forEach(function (b) {
      if (up(b, 4, function (x) { return NOT_PAGER.test(names(x)); }) && !PAGER.test(names(b))) return;
      var now = currentOf(b), want = now + 1, after = null, past = false, list = pressable(b).filter(function (e) { return duds.indexOf(key(e)) < 0 && !off(e) && visible(e) && !otherSite(link(e)); });
      list.forEach(function (e) {
        var n = number(e);
        if (n === want && !best) best = { e: e, href: link(e), text: String(want), score: PAGER.test(names(b)) ? 70 : 50 };
        if (n && n < want) after = null;
        if (/^(\.{2,}|…|\[\.\.\.\])$/.test(label(e)) && now % 5 === 0) after = e;   // 1 to 10 are shown, and the dots open 11 to 20
      });
      if (!best && after) best = { e: after, href: link(after), text: '…', score: 45 };
      if (!best) {   // 1-20, 21-40, 41-60
        var end = 0;
        var w = document.createTreeWalker(b, 4), t, m0;
        while (!end && (t = w.nextNode())) if ((m0 = RANGE.exec(norm(t.nodeValue))) && !t.parentElement.closest(CLICK)) end = +m0[2];
        list.forEach(function (e) { var m = RANGE.exec(label(e)); if (!m) return; if (!end && (!link(e) || link(e) === noHash(location.href) || MARK.test(e.getAttribute('class') || ''))) end = +m[2]; });
        list.forEach(function (e) { var m = RANGE.exec(label(e)); if (!best && m && +m[1] === (end || +(RANGE.exec(label(list[0])) || [0, 0, 0])[2]) + 1) best = { e: e, href: link(e), text: label(e), score: 45 }; });
      }
    });
    return { best: best, seen: boxes.some(function (b) { return PAGER.test(names(b)); }) };
  }
  function findMore() {
    var best = null, tall = layout() ? document.documentElement.scrollHeight : 0;
    pressable().forEach(function (e) {
      if (duds.indexOf(key(e)) >= 0) return;
      var t = bare(label(e)).replace(/\s*\(?\d[\d,. ]*\)?( (more|of \d+|left|remaining))?$/, '').trim(), s = isMore[t] || /^(load|show) (\d+ )?more( \w+)?$/.test(t) && !/less|detail|info|text|option|filter/.test(t) ? 60 : isWeakMore[t] ? 30 : 0;
      if (!s) return;
      if (t === 'show more' || t === 'view more' || t === 'see more') s = 30;
      if (/(load|show|view)[-_]?more/i.test(names(e))) s += 15;
      if (link(e) && noHash(link(e)) !== noHash(location.href) && s < 60) return;   // goes to another page
      if (otherSite(link(e))) return;
      if (tall && e.getBoundingClientRect().top + window.scrollY < tall * 0.4) s -= 20;
      if (up(e, 5, function (x) { return /(filter|facet|comment|description|review|menu|dropdown)/i.test(names(x)) || x.tagName === 'NAV'; })) s -= 40;
      if (s < 30 || off(e) || !visible(e)) return;
      if (!best || s > best.score) best = { e: e, score: s, text: label(e), href: link(e) && noHash(link(e)) !== noHash(location.href) ? link(e) : '' };
    });
    return best;
  }
  function use(kind, b) { target = b.e; return { kind: kind, text: norm(b.text).slice(0, 40), href: b.href || '' }; }

  /// What leads to the next page: next, number, pick (a drop-down or box), more, head (an address), guess (count the address up),
  /// end (there is a list of pages and this is the last), or none.
  P.find = function () {
    target = null;
    var n = findNext();
    if (n.best) return use('next', n.best);
    var d = n.ended ? { best: null, seen: true } : findNumber();
    if (d.best) return use('number', d.best);
    var s = findPicker();
    if (s && !s.last && !n.ended && duds.indexOf(key(s.e)) < 0) return use('pick', s);
    var m = findMore();
    if (m) return use(m.href ? 'next' : 'more', m);
    if (n.ended || s && s.last) return { kind: 'end', text: '', href: '' };
    var h = d.seen && !P.addressNumber(noHash(location.href)) ? null : findAddress();
    if (h) return { kind: 'head', text: '', href: h };
    if (d.seen) return { kind: 'end', text: '', href: '' };
    var u = P.addressNumber(noHash(location.href));
    if (u && u.step && u.n > 0 && u.n <= 500) return { kind: 'guess', text: String(u.n + 1), href: u.template.replace('{page}', u.n + 1) };
    return { kind: 'none', text: '', href: '' };
  };

  // ---------------------------------------------------------------- the button you point at
  function describe(e) {
    var path = [], x = e;
    while (x && x.nodeType === 1 && x !== document.body && path.length < 7) {
      if (x.id && !/\d{3,}/.test(x.id)) { path.unshift('#' + CSS.escape(x.id)); break; }
      var c = (x.getAttribute('class') || '').split(/\s+/).filter(function (k) { return /^[a-z][\w-]{2,30}$/i.test(k) && !/\d{3,}|active|hover|focus|disabled|current/i.test(k); }).slice(0, 2);
      path.unshift(x.tagName.toLowerCase() + c.map(function (k) { return '.' + CSS.escape(k); }).join(''));
      x = x.parentElement;
    }
    return { path: path.join(' > '), text: norm(label(e)).slice(0, 60), hint: (hints(e)[0] || '').slice(0, 60), rel: e.getAttribute('rel') || '', tag: e.tagName };
  }
  P.findPicked = function (d) {
    target = null;
    var list = [], best = null, dead = false;
    try { list = Array.prototype.slice.call(document.querySelectorAll(d.path)); } catch (x) { }
    if (!list.length && !(d.css && !d.text)) list = pressable();
    list.forEach(function (e) {
      var s = d.css && !d.text ? 3 : 0, t = norm(label(e)), h = hints(e)[0] || '';
      if (d.text && t === d.text) s += 5; else if (d.text && bare(t) === bare(d.text)) s += 4;
      if (d.hint && (h === d.hint || h && bare(h) === bare(d.hint))) s += 4;
      if (d.rel && (e.getAttribute('rel') || '') === d.rel) s += 2;
      if (!d.text && !d.hint && list.length === 1) s += 3;
      if (/^\d+$/.test(d.text)) s = 0;
      if (s < 3 || !visible(e)) return;
      if (off(e)) { dead = true; return; }
      if (d.css && !d.text && (isNext[bare(t || h)] || NEXTISH.test(bare(t || h)))) s += 1;
      if (!best || s > best.score || s === best.score && d.css && !d.text) best = { e: e, score: s, text: t || h || 'your button', href: link(e) };   // next to a Previous that looks the same, it's the later one
    });
    if (/^\d+$/.test(d.text)) { var n = findNumber(); if (n.best) return use('number', n.best); }   // pointed at a page number
    if (!best) return { kind: 'end', text: '', href: '' };
    var m = bare(best.text);
    return use(isMore[m] || isWeakMore[m] ? 'more' : 'next', best);
  };
  /// What can be pressed here, the likely ways to the next page first: for programs that pick one themselves.
  P.buttons = function () {
    var out = [], had = {};
    pressable().slice(0, 3000).forEach(function (e) {
      var t = label(e) || hints(e)[0] || ''; if (!t || t.length > 40 || e.closest('[data-page-saver]') || !visible(e)) return;
      var d = describe(e), w = bare(t), k = t + '\n' + d.path; if (had[k]) return; had[k] = 1;
      out.push({ text: t, selector: d.path, url: link(e), rank: number(e) || isNext[w] || isMore[w] || NEXTISH.test(w) || ARROW.test(t) || up(e, 6, function (x) { return PAGER.test(names(x)); }) ? 0 : e.tagName !== 'A' || !link(e) ? 1 : 2, at: out.length });
    });
    out.sort(function (a, b) { return a.rank - b.rank || a.at - b.at; });
    return out.slice(0, 60).map(function (o) { return { text: o.text, selector: o.selector, url: o.url }; });
  };
  P.pick = function (on) {
    if (picking) { picking(); picking = null; }
    P.picked = null;
    if (!on) return true;
    var box = document.createElement('div'), hit = null;
    box.setAttribute('data-page-saver', '1');
    box.style.cssText = 'all:initial;position:fixed;z-index:2147483647;pointer-events:none;border:4px solid #e0195a;background:rgba(224,25,90,.18);display:none';
    document.documentElement.appendChild(box);
    function real(ev) { var e = (ev.composedPath && ev.composedPath()[0]) || ev.target; if (e.nodeType !== 1) e = e.parentElement; return e && e.closest && e.closest(CLICK) || e; }
    function move(ev) { hit = real(ev); if (!hit) return; var r = hit.getBoundingClientRect(); box.style.display = 'block'; box.style.left = r.left - 4 + 'px'; box.style.top = r.top - 4 + 'px'; box.style.width = r.width + 'px'; box.style.height = r.height + 'px'; }
    function stop(ev) { ev.preventDefault(); ev.stopImmediatePropagation(); }
    function click(ev) { stop(ev); hit = real(ev); if (!hit) return; var d = describe(hit); P.pick(false); P.picked = d; }
    function key(ev) { if (ev.key === 'Escape') { stop(ev); P.pick(false); P.picked = { cancelled: true }; } }
    var list = [['mousemove', move], ['click', click], ['mousedown', stop], ['mouseup', stop], ['pointerdown', stop], ['pointerup', stop], ['keydown', key]];
    list.forEach(function (l) { window.addEventListener(l[0], l[1], true); });
    picking = function () { list.forEach(function (l) { window.removeEventListener(l[0], l[1], true); }); box.remove(); };
    return true;
  };
  P.takePicked = function () { var p = P.picked || null; P.picked = null; return p; };

  /// Draws a ring round the button it will use, so you can see it found the right one.
  P.show = function () {
    P.hide();
    if (!target || !target.isConnected) return false;
    target.scrollIntoView({ block: 'center' });
    var box = document.createElement('div');
    box.setAttribute('data-page-saver', '1');
    var r = target.getBoundingClientRect();
    box.style.cssText = 'all:initial;position:absolute;z-index:2147483647;pointer-events:none;border:4px solid #e0195a;border-radius:6px;box-shadow:0 0 0 4px rgba(255,255,255,.9);left:' + (r.left + scrollX - 8) + 'px;top:' + (r.top + scrollY - 8) + 'px;width:' + (r.width + 8) + 'px;height:' + (r.height + 8) + 'px';
    document.documentElement.appendChild(box);
    return true;
  };
  P.hide = function () { document.querySelectorAll('[data-page-saver]').forEach(function (e) { e.remove(); }); return true; };

  function turn(e, win) {
    if (e.tagName === 'SELECT') {
      var v = (e.options[e.selectedIndex + 1] || {}).value || '';
      e.selectedIndex++;
      e.dispatchEvent(new win.Event('input', { bubbles: true })); e.dispatchEvent(new win.Event('change', { bubbles: true }));
      if (/^(https?:|\/|\?)/.test(v) && !e.getAttribute('onchange')) { var u = new URL(v, location.href).href; if (!otherSite(u)) setTimeout(function () { location.href = u; }, 400); }
    } else {
      Object.getOwnPropertyDescriptor(win.HTMLInputElement.prototype, 'value').set.call(e, String(+e.value + 1));   // so sites built with React notice
      e.dispatchEvent(new win.Event('input', { bubbles: true })); e.dispatchEvent(new win.Event('change', { bubbles: true }));
      ['keydown', 'keypress', 'keyup'].forEach(function (k) { e.dispatchEvent(new win.KeyboardEvent(k, { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true })); });
    }
    var f = e.form;
    if (f && f.elements.length <= 6 && !e.getAttribute('onchange')) { var b = f.querySelector('button,input[type=submit],input[type=image]'); if (b) b.click(); else if (f.requestSubmit) f.requestSubmit(); }
    return 'press';
  }
  /// Goes on: follows the link when there is a real one, otherwise presses the button.
  P.go = function (press) {
    P.hide();
    if (!target || !target.isConnected) return 'gone';
    var win = target.ownerDocument.defaultView || window, href = link(target);
    if (target.tagName === 'SELECT' || target.tagName === 'INPUT' && /^(text|number|tel|)$/.test(target.getAttribute('type') || '')) return turn(target, win);
    if (win !== window) { target.click(); return 'press'; }   // inside a frame, only the frame moves
    if (!press && href && noHash(href) !== noHash(location.href)) { location.href = href; return 'link'; }
    target.scrollIntoView({ block: 'center' });
    target.click();
    return 'press';
  };

  // ---------------------------------------------------------------- page numbers in the address
  /// Finds the page number in an address, and where it sits: {n, template, step}
  P.addressNumber = function (u) {
    var m = /([?&](?:page|paged|p|pg|pn|pag|cp|pageno|page_no|pagenum|pagenumber|page_num|page_number|pageindex|page_index|pageid|_page|currentpage|current_page|curpage|cpage|seite|pagina|sida|side|strona|str|stranka|oldal|sivu|sayfa|trang|hal|halaman|hoja|lap)=)(\d{1,6})(?=&|#|$)/i.exec(u)
      || /(\/(?:page|p|pg|pages|seite|pagina|sida|side|strona|sayfa|halaman)[\/_-]?)(\d{1,6})(?=\/|\?|#|\.|$)/i.exec(u) || /([-_]page[-_]?)(\d{1,6})(?=\/|\?|#|\.|$)/i.exec(u) || /([-_]p)(\d{1,4})(?=\/|\?|#|\.html?|$)/i.exec(u) || /(\/index[-_]?)(\d{1,4})(?=\.(?:html?|php|aspx?)(?:\?|#|$))/i.exec(u);
    if (m) return { n: +m[2], step: 1, template: u.slice(0, m.index) + m[1] + '{page}' + u.slice(m.index + m[0].length) };
    m = /([?&](?:start|offset|from|skip|first|startrow|start_index|startat|begin|ofs)=)(\d{1,7})(?=&|#|$)/i.exec(u);
    if (m) return { n: +m[2], step: 0, template: u.slice(0, m.index) + m[1] + '{page}' + u.slice(m.index + m[0].length) };
    return null;
  };
  /// Works out the address pattern from this address and the page links on it.
  P.addressPattern = function () {
    var here = P.addressNumber(location.href), found = {}, best = null;
    all('a[href]').forEach(function (a) {
      var h = link(a); if (!h || otherSite(h)) return;
      var n = P.addressNumber(noHash(h)); if (!n) return;
      var f = found[n.template] || (found[n.template] = { template: n.template, seen: [], pager: 0 });
      if (f.seen.indexOf(n.n) < 0) f.seen.push(n.n);
      if (number(a) || pagerOf(a)) f.pager++;
    });
    if (here) { best = found[here.template] || { template: here.template, seen: [] }; }
    else Object.keys(found).forEach(function (k) { if (found[k].pager && (!best || found[k].pager > best.pager)) best = found[k]; });
    if (!best) { var n = findNext().best, t = n && n.href && P.addressNumber(noHash(n.href)); if (t) best = found[t.template]; }
    if (!best) return null;
    var s = best.seen.concat(here ? [here.n] : []).sort(function (a, b) { return a - b; }), step = 1;
    if (here && here.step === 0 || /[?&](start|offset|from|skip|first|startrow|start_index)=\{page\}/i.test(best.template)) {
      step = 0;
      for (var i = 1; i < s.length; i++) if (s[i] > s[i - 1] && (!step || s[i] - s[i - 1] < step)) step = s[i] - s[i - 1];
      step = step || (s[0] > 0 ? s[0] : 10);
    }
    return { template: best.template, from: here ? here.n : step > 1 ? 0 : 1, to: s.length ? s[s.length - 1] : 1, step: step };
  };

  // ---------------------------------------------------------------- reading the page
  function hash(s) { var h = 5381; for (var i = 0; i < s.length; i++) h = (h * 33 ^ s.charCodeAt(i)) | 0; return h; }
  /// Fingerprint of what is on the page, to tell when it changed and when it is one we already have.
  P.print = function () {
    var out = {}, docs = [document], n = 0;
    all('iframe,frame').forEach(function (f) { var d = inside(f); if (d) docs.push(d); });
    docs.forEach(function (doc) { var w = doc.createTreeWalker(doc.body || doc.documentElement, 4), t;
    while ((t = w.nextNode()) && n < 6000) {
      var p = t.parentElement, s = norm(t.nodeValue);
      if (!p || s.length < 2 || /^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE)$/.test(p.tagName) || /^\d{1,2}:\d\d/.test(s) || p.closest('[data-page-saver]') || s.length < 25 && up(p, 5, function (x) { return PAGER.test(names(x)); })) continue;
      out[hash(s)] = 1; n++;
    } });
    all('a[href],img[src]').slice(0, 4000).forEach(function (e) {
      if (e.tagName === 'A' && P.addressNumber(link(e))) return;   // page links differ even when the page is the same
      out[hash(e.tagName + (e.getAttribute('href') || e.getAttribute('src') || '').slice(0, 300))] = 1;
    });
    return Object.keys(out).map(Number);
  };
  /// Small numbers that stop moving once a page has finished filling in.
  P.pulse = function () {
    var b = document.body, imgs = 0;
    Array.prototype.forEach.call(document.images, function (i) { if (!i.complete) imgs++; });
    return { ready: document.readyState === 'complete', nodes: document.getElementsByTagName('*').length, text: b ? (b.textContent || '').length : 0, waiting: imgs, height: Math.max(document.documentElement.scrollHeight, b ? b.scrollHeight : 0) };
  };
  /// The page number this page has on its site, 1 when it doesn't say.
  P.at = function () {
    var u = P.addressNumber(noHash(location.href));
    if (u && u.step && u.n > 0 && u.n <= 5000) return u.n;
    var box = null; pressable().some(function (e) { if (number(e) && visible(e)) box = pagerOf(e); return !!box; });
    var n = box && !up(box, 4, function (x) { return NOT_PAGER.test(names(x)); }) ? currentOf(box) : 1;
    return n > 0 && n <= 5000 ? n : 1;
  };
  P.text = function () { var b = document.body; return b ? (b.innerText === undefined ? b.textContent : b.innerText).slice(0, 400000) : ''; };
  P.info = function () { return { title: norm(document.title), url: location.href, width: Math.max(document.documentElement.scrollWidth, innerWidth), height: Math.max(document.documentElement.scrollHeight, document.body ? document.body.scrollHeight : 0) }; };

  function scroller() {   // most pages scroll themselves, some scroll a box in the middle
    var d = document.scrollingElement || document.documentElement;
    if (!layout() || d.scrollHeight > innerHeight + 80) return d;
    var best = d, size = 0;
    document.querySelectorAll('main,div,section,ul').forEach(function (e) {
      if (e.scrollHeight <= e.clientHeight + 80 || e.clientHeight < innerHeight * 0.5) return;
      if (/(auto|scroll)/.test(getComputedStyle(e).overflowY) && e.clientWidth * e.clientHeight > size) { best = e; size = e.clientWidth * e.clientHeight; }
    });
    return best;
  }
  /// One screen down. Says whether that was the bottom, and how tall the page is now.
  P.down = function () {
    var s = scroller(), view = s === document.documentElement || s === document.body ? innerHeight : s.clientHeight;
    s.scrollTop = s.scrollTop + Math.max(200, view * 0.85);
    return { at: s.scrollTop + view, height: s.scrollHeight, end: s.scrollTop + view >= s.scrollHeight - 4 };
  };
  P.bottom = function () { var s = scroller(); s.scrollTop = Math.max(0, s.scrollHeight - innerHeight - 300); s.scrollTop = s.scrollHeight; return s.scrollHeight; };
  P.top = function () { scroller().scrollTop = 0; window.scrollTo(0, 0); return true; };
  /// Pictures that wait to be scrolled to are asked for now.
  P.wake = function () {
    document.querySelectorAll('img').forEach(function (i) {
      if (i.loading === 'lazy') i.loading = 'eager';
      var s = i.getAttribute('data-src') || i.getAttribute('data-lazy-src') || i.getAttribute('data-original'), now = i.getAttribute('src') || '';
      if (s && (!now || /^data:/.test(now)) && !/^(javascript|data):/i.test(s)) i.src = s;
    });
    return true;
  };

  // ---------------------------------------------------------------- the list on the page
  var FILE = /\.(zip|rar|7z|gz|exe|msi|dmg|apk|iso|pdf|mp4|webm|mov|avi|mkv|wmv|mp3|wav|jpe?g|png|gif|webp|avif|svg|bmp|docx?|xlsx?|pptx?|csv|torrent)([?#]|$)/i;
  var ASIDE = /(^|[-_\s])(nav|navbar|menu|footer|sidebar|breadcrumbs?|cookie|social|share|tagcloud|filters?|facets?|toolbar|comments?|related|recommended)([-_\s]|$)/i;
  var MONEY = '(?:(?:US|AU|NZ|CA|HK|SG|A|C|R|S)?[$\u20ac\u00a3\u00a5\u20b9\u20a9\u20bd\u20ba]|(?:AUD|USD|EUR|GBP|NZD|CAD|CHF|ZAR|INR|JPY|SEK|NOK|DKK|PLN)\\b)\\s?\\d[\\d.,\u00a0\u202f\' ]*\\d|(?:US|AU|NZ|CA|A|C|R)?[$\u20ac\u00a3\u00a5\u20b9]\\s?\\d|\\d[\\d.,\u00a0\u202f]*\\s?(?:\u20ac|\u00a3|kr\\b|z\u0142|K\u010d|Ft\\b|(?:AUD|USD|EUR|GBP|NZD|CAD|CHF)\\b)';
  var PRICE = new RegExp(MONEY), ONLY_PRICE = new RegExp('^(?:from|now|only|price:?|sale:?)?\\s*(' + MONEY + ')\\s*(?:each|ea|inc\\.? gst)?$', 'i');
  function words(e) {   // the pieces of text in it, in order
    var out = [], w = document.createTreeWalker(e, 4), t;
    while ((t = w.nextNode())) { var s = norm(t.nodeValue); if (s && !/^(SCRIPT|STYLE|NOSCRIPT|TEMPLATE)$/.test(t.parentElement.tagName)) out.push(s); }
    return out;
  }
  function priceOf(e) {
    var got = '';
    Array.prototype.some.call(e.querySelectorAll('*'), function (x) {
      var t = x.textContent; if (!t || t.length > 40 || !/\d/.test(t) || x.closest('del,s,strike') || /(^|[-_\s])(old|was|before|strike|rrp|original|regular|compare|list-?price)([-_\s]|$)/i.test(names(x) + ' ' + names(x.parentElement))) return false;
      var m = ONLY_PRICE.exec(norm(t)); if (m) got = norm(m[1]); return !!got;
    });
    if (!got) { var m = PRICE.exec(words(e).join(' ')); if (m) got = norm(m[0]); }
    return got;
  }
  function pictureOf(e) {
    var best = null, size = -1, wide = layout();
    (e.tagName === 'IMG' ? [e] : Array.prototype.slice.call(e.querySelectorAll('img'))).forEach(function (i) {
      var r = i.getBoundingClientRect(), a = wide ? r.width * r.height : 0;
      var src = i.currentSrc || i.src || ''; if (!src || /^data:/.test(src)) src = i.getAttribute('data-src') || i.getAttribute('data-original') || i.getAttribute('data-lazy-src') || src;
      if (!src || wide && (r.width < 40 || r.height < 40) || a <= size) return;
      try { src = new URL(src, location.href).href; } catch (x) { return; }
      size = a; best = { src: /^https?:/.test(src) ? src : '', alt: norm(i.alt), box: [Math.round(r.left + scrollX), Math.round(r.top + scrollY), Math.round(r.width), Math.round(r.height)] };
    });
    if (best || !wide) return best;
    Array.prototype.some.call(e.querySelectorAll('[style*=background]'), function (x) {
      var m = /url\(["']?(https?:[^"')]+)/.exec(getComputedStyle(x).backgroundImage || ''), r = x.getBoundingClientRect();
      if (m && r.width > 40 && r.height > 40) best = { src: m[1], alt: '', box: [Math.round(r.left + scrollX), Math.round(r.top + scrollY), Math.round(r.width), Math.round(r.height)] };
      return !!best;
    });
    return best;
  }
  /// The things this page lists, such as products, galleries or articles: a name, link, price, picture and the other words of each.
  /// key says which kind of row they are, so the pages after the first are read the same way.
  P.items = function (want) {
    var sigs = new Map(), groups = {}, here = noHash(location.href);
    function sig(e) {
      var s = sigs.get(e); if (s) return s;
      var c = (e.getAttribute('class') || '').split(/\s+/).filter(function (k) { return k && !/^(first|last|odd|even|active|current|featured|new|sale|hidden|visible|clearfix|animated|loaded|selected|lazy)$/i.test(k); })[0] || '';
      s = e.tagName.toLowerCase() + (c ? '.' + c.replace(/\d+/g, '#') : ''); sigs.set(e, s); return s;
    }
    var links = Array.prototype.slice.call(document.querySelectorAll('a[href]'), 0, 6000).filter(function (a) {
      var h = link(a); if (!h || noHash(h) === here || a.closest('[data-page-saver]')) return false;
      var n = P.addressNumber(noHash(h));
      if (up(a, 5, function (x) { return PAGER.test(names(x)); }) || number(a) && n || n && (isNext[bare(label(a))] || samePath(n.template, location.pathname.replace(/\/$/, '')) && n.step)) return false;
      return true;
    });
    links.forEach(function (a) {
      for (var e = a, i = 0; e && e.parentElement && e !== document.body && i < 9; i++, e = e.parentElement) {
        var k = sig(e.parentElement) + '>' + sig(e), g = groups[k] || (groups[k] = new Map());
        var l = g.get(e); if (l) l.push(a); else g.set(e, [a]);
      }
    });
    function read(k) {
      var g = groups[k]; if (!g) return null;
      var els = [], often = {};
      g.forEach(function (l, e) { els.push(e); });
      if (els.length > 1) els = els.filter(function (e) { return !els.some(function (o) { return o !== e && e.contains(o); }); });
      if (els.length > 800) els = els.slice(0, 800);
      els.forEach(function (e) { var seen = {}; g.get(e).forEach(function (a) { var h = noHash(link(a)); if (!seen[h]) { seen[h] = 1; often[h] = (often[h] || 0) + 1; } }); });
      var rows = [], had = {};
      els.forEach(function (e) {
        var best = null, top = -99, times = {}, l = g.get(e);
        l.forEach(function (a) { var h = noHash(link(a)); times[h] = (times[h] || 0) + 1; });
        l.forEach(function (a) {
          var h = noHash(link(a)), t = label(a), s = Math.min(t.length, 60) / 10 + Math.min(times[h] - 1, 3);
          if (a.closest('h1,h2,h3,h4,h5,h6') && e.contains(a.closest('h1,h2,h3,h4,h5,h6')) || a.querySelector('h1,h2,h3,h4,h5,h6')) s += 6;
          if (a.querySelector('img')) s += 2;
          if (/(title|name|headline)/i.test(names(a))) s += 2;
          if (often[h] > 1 && els.length > 2) s -= 7;
          if (otherSite(h)) s -= 2;
          if (/\/(tags?|categor(y|ies)|authors?|users?|profile|login|cart|checkout|wishlist|comments?)([\/?]|$)/i.test(h)) s -= 3;
          if (s > top) { top = s; best = a; }
        });
        if (!best || top < -3) return;
        var url = link(best); l.forEach(function (a) { if (noHash(link(a)) === noHash(url) && label(a).length > label(best).length && label(a).length <= 200) best = a; });
        if (had[noHash(url)]) return; had[noHash(url)] = 1;
        rows.push({ e: e, a: best, url: url, main: label(best).length, text: norm(e.textContent).length, img: e.querySelector('img') || e.tagName === 'IMG' ? 1 : 0, head: e.querySelector('h1,h2,h3,h4,h5,h6') || e.closest('h2,h3,h4') ? 1 : 0 });
      });
      return rows;
    }
    function worth(rows) {
      var n = rows.length; if (n < 3) return 0;
      var sum = function (k) { return rows.reduce(function (s, r) { return s + r[k]; }, 0) / n; }, text = sum('text'), img = sum('img'), f = Math.min(n, 60) + Math.max(0, n - 60) / 10, e = rows[0].e;
      if (img >= 0.5) f *= 1.6;
      if (sum('head') >= 0.5) f *= 1.3;
      if (text < 15 && img < 0.5) f *= 0.35;
      if (text > 1500) f *= 0.4;
      if (e.tagName === 'A' && img < 0.5 && sum('head') < 0.5) { var homes = []; rows.forEach(function (r) { if (homes.indexOf(r.e.parentElement) < 0) homes.push(r.e.parentElement); }); if (homes.length >= n / 3) f *= 0.4; }   // links inside rows, not the rows
      f *= 1 + Math.min(sum('main'), 40) / 80;
      f *= 1 + Math.min(text, 300) / 3000;
      if (e.closest('nav,footer,aside,[role=navigation],[role=contentinfo],[role=complementary]') || e.closest('header') && !e.closest('main,article') || up(e, 5, function (x) { return x !== document.body && ASIDE.test((x.getAttribute('class') || '') + ' ' + (x.id || '')); })) f *= 0.12;
      if (layout()) { var a = 0; rows.slice(0, 20).forEach(function (r) { var q = r.e.getBoundingClientRect(); a += q.width * q.height; }); a /= Math.min(n, 20); if (a < 3000) f *= 0.5; if (a < 20) f = 0; }
      return f;
    }
    var key = '', rows = null, best = 0;
    if (want) { rows = read(want); if (rows && rows.length) key = want; else rows = null; }
    if (!rows) Object.keys(groups).forEach(function (k) {
      if (groups[k].size < 3) return;
      var r = read(k), w = worth(r); if (w > best) { best = w; rows = r; key = k; }
    });
    if (!rows || !want && best < 2) return { key: '', items: [] };
    return { key: key, items: rows.map(function (r) {
      var h = r.e.querySelector('h1,h2,h3,h4,h5,h6'), pic = pictureOf(r.e), price = priceOf(r.e);
      var named = r.e.querySelector('[class*=title],[class*=name],[itemprop=name]');
      var name = r.main > 2 && (!h || r.a.contains(h) || h.contains(r.a)) ? norm((r.a.querySelector('h1,h2,h3,h4,h5,h6') || r.a).textContent) : '';
      if (name.length < 3 || name.length > 200) name = h && norm(h.textContent) || named && norm(named.textContent) || norm(r.a.getAttribute('title') || r.a.getAttribute('aria-label')) || pic && pic.alt || name || norm(r.e.textContent);
      if (name.length < 3 && pic && pic.alt) name = pic.alt;
      var more = words(r.e).filter(function (t, i, all) { return t !== price && name.indexOf(t) < 0 && all.indexOf(t) === i && !/^[|\u00b7\u2022,.:\/$\u20ac\u00a3-]+$/.test(t); }).join(' \u00b7 ');
      return { name: name.slice(0, 250), url: r.url, price: price, image: pic ? pic.src : '', box: pic ? pic.box : null, more: more.slice(0, 500), file: FILE.test(r.url.split('?')[0]) };
    }) };
  };

  // ---------------------------------------------------------------- things only a person should do
  P.block = function () {
    var title = norm(document.title).toLowerCase(), text = document.body ? (document.body.innerText === undefined ? document.body.textContent : document.body.innerText) || '' : '', small = norm(text).length < 1500;
    var frame = Array.prototype.some.call(document.querySelectorAll('iframe'), function (f) {
      if (!/(hcaptcha\.com|recaptcha\/(api2|enterprise)\/bframe|challenges\.cloudflare\.com|arkoselabs|funcaptcha|captcha-delivery\.com|geo\.captcha|px-captcha)/i.test(f.src || '')) return false;
      if (!visible(f)) return false;
      if (!layout()) return true;
      var r = f.getBoundingClientRect(); return r.width > 150 && r.height > 50 && r.top > -500 && r.left > -500;
    });
    if (/^(just a moment|attention required|verify you are human|are you a robot|robot check|security check|one more step|human verification|pardon our interruption|checking your browser|bot verification)/.test(title)
      || frame && (small || /bframe/.test(document.documentElement.innerHTML) && Array.prototype.some.call(document.querySelectorAll('iframe[src*=bframe]'), function (f) { return layout() && f.getBoundingClientRect().height > 300 && visible(f); }))
      || document.querySelector('#challenge-form,#px-captcha,.cf-turnstile,.g-recaptcha,.h-captcha') && small && !document.querySelector('input[type=password]') && !document.querySelector('form textarea')
      || small && /(verify (that )?you are (a )?human|confirm you are (a )?human|not a robot|unusual traffic from your)/i.test(text)) return 'human';
    var pass = Array.prototype.some.call(document.querySelectorAll('input[type=password]'), visible);
    return pass ? 'signin' : '';
  };
})();
