// Called on demand. The only write is the guarded click at the end.
(function inspect(request) {
  'use strict';
  if (location.origin !== 'https://user.qzone.qq.com') return {state:'login'};
  const one = (el, sel) => el.querySelector(sel);
  const attr = (el, key) => el && el.getAttribute(key) || '';
  const value = (str, re) => (String(str || '').match(re) || [])[1] || '';
  const uin = raw => value(raw, /^o?0*([1-9]\d{4,11})$/);
  const visible = el => {
    if (!el || !el.isConnected || !el.getClientRects().length) return false;
    if (el.checkVisibility) return el.checkVisibility({visibilityProperty:true,opacityProperty:true});
    return getComputedStyle(el).visibility === 'visible';
  };
  const shown = sel => Array.from(document.querySelectorAll(sel)).some(visible);
  const clean = (element, length) => String(element && element.textContent || '')
    .replace(/[\u202A-\u202E\u2066-\u2069]/g,'').replace(/\s+/g,' ').trim().slice(0, length);
  if (shown('#tcaptcha_transform_dy, #tcaptcha_iframe_dy, iframe[src*="captcha.qq.com"], iframe[src*="captcha.gtimg.com"], #verify_dialog, #verifycode_dialog')) {
    return {state:'verify'};
  }
  if (shown('#login_div, iframe#login_frame, iframe[src*="ptlogin2.qq.com/cgi-bin/"]')) return {state:'login'};
  const dialogs = '.qz_dialog, .qz_dialog_layer, .qz_msgbox_layer, .ui-dialog, [role="alert"], [role="dialog"], .mod-dialog, #QM_Tips';
  for (const box of document.querySelectorAll(dialogs)) {
    if (!visible(box) || box.closest('.f-single')) continue;
    if (/请.{0,4}登录|登录.{0,4}(失效|超时|过期)/.test(clean(box, 300))) return {state:'login'};
    if (/频繁|验证码|安全验证|操作异常|操作失败|点赞失败|系统繁忙|稍后再试|暂时无法|已被限制/.test(clean(box, 300))) {
      return {state:'verify'};
    }
  }
  const pathUin = value(location.pathname, /^\/([1-9]\d{4,11})(?:\/|$)/);
  const loginUin = uin(window.g_iLoginUin), spaceUin = uin(window.g_iUin);
  const account = loginUin || pathUin;
  if (!account || (pathUin && account !== pathUin) || (spaceUin && spaceUin !== account) ||
      (request.account && request.account !== account)) return {state:'away'};
  const root = one(document, '#feed_friend_list, #feeds_friend_list');
  const home = /^\/[1-9]\d{4,11}(?:\/infocenter)?\/?$/.test(location.pathname);
  const info = /\/infocenter\/?$/.test(location.pathname);
  if (!home || /^#(?:!\/?)?(?:app=|canvas|profile|photo|blog|mood|myhome)/i.test(location.hash)) return {state:'away', account};
  if (root && !visible(root) && root.children.length) return {state:'waiting',account};
  if (!root && !(info || shown('#feed_friend_refresh'))) return {state:'waiting',account};
  const list = root || document;
  const cards = Array.from(list.querySelectorAll('li.f-single, .f-single, [id^="feed_"][data-key]'));
  const items = new Map();
  const ignored = new Set();
  let unknown = 0, detected = 0;
  for (const card of cards) {
    if (card.matches('.f-single') && card.parentElement.closest('.f-single')) continue;
    if (!card.matches('.f-single') && card.closest('.f-single')) continue;
    if (card.matches('.f-ad, .feed-ad, .qz-ad, .advert, [data-adid], [data-ad-id], [data-is-ad="1"]') ||
        one(card,'.f-ad, .qz-ad, .feed-ad, .f-ad-tag, .ad-tag, .mod-ad, [data-adid]')) continue;
    if (!visible(card)) continue;
    const button = Array.from(card.querySelectorAll('a.qz_like_btn_v3,button.qz_like_btn_v3,a.qz_like_btn,button.qz_like_btn'))
      .find(b => visible(b) && !b.closest('.comments-item,.comments-list,.mod-comments,.mod-comments-sub,.f-reprint,.f-quote,.f-ct-comment,.comment-item,.reply-list'));
    if (!button) continue;
    const log = attr(button,'data-clicklog').trim().toLowerCase();
    const isLike = attr(button,'data-islike').trim().toLowerCase();
    const pressed = attr(button,'aria-pressed');
    const label = attr(button,'title') + attr(button,'aria-label') + clean(button, 32);
    const liked = button.matches('.item-on,.liked,.is-liked') ||
      /^(cancellike|unlike|cancel_like)$/.test(log) || /^(1|true)$/.test(isLike) ||
      pressed === 'true' || /取消(?:点)?赞|已(?:点)?赞/.test(label);
    // Any sign of "already liked" wins, even if another flag is stale.
    const namedLike = !!attr(button,'data-unikey') &&
      [attr(button,'title'), attr(button,'aria-label'), clean(button,32)].some(t => /^(?:点)?赞$/.test(t.trim()));
    const canLike = (!log || log === 'like') && (!isLike || /^(0|false)$/.test(isLike)) &&
      (log === 'like' || /^(0|false)$/.test(isLike) || (pressed === 'false' && /赞/.test(label)) || namedLike) &&
      !button.matches('[disabled],.disabled,[aria-disabled="true"]') &&
      !/^(?:https?:|\/\/)/i.test(attr(button,'href').trim());
    if (!liked && !canLike) { unknown++; continue; }
    const meta = one(card,'[name="feed_data"]');
    const nick = one(card,'.f-nick a.f-name, .f-nick a[link^="nameCard_"], .f-nick a, a.f-name[link^="nameCard_"]');
    const number = value(attr(nick,'link'), /^nameCard_([1-9]\d{4,11})(?:\D|$)/) ||
      value(attr(nick,'href'), /^(?:https?:)?\/\/user\.qzone\.qq\.com\/([1-9]\d{4,11})(?:\D|$)/);
    const uid = uin(attr(meta,'data-uin')) || uin(attr(card,'data-uin')) || uin(attr(nick,'data-uin'));
    const fromId = value(card.id, /^feed_([1-9]\d{4,11})_/);
    const author = number || uid || fromId;
    const key = attr(button,'data-unikey') || attr(meta,'data-tid') || attr(card,'data-key') ||
      attr(button,'data-curkey') || (fromId ? card.id : '');
    if (!author || !key || key.length > 1024) { unknown++; continue; }
    detected++;
    if ([number, uid, fromId].includes(account)) continue;
    const id = author + ':' + key;
    if (ignored.has(id)) continue;
    const prev = items.get(id);
    if (prev && !liked) continue;
    if (prev && prev.item.liked) continue;
    if (liked) ignored.add(id);
    const name = clean(nick, 28) || clean(one(card,'.f-nick'), 28) || '好友 ' + author.slice(-4);
    const text = clean(one(card,'.f-info,.f-content .txt-box,.feed-content'), 52) || '图片或其他动态';
    items.set(id, {item: {id, name, text, liked}, button});
  }
  if (!detected && (unknown || cards.length)) return {state:'unsupported',account};
  if (!detected && !root) return {state:'waiting',account};
  if (request.action === 'like') {
    const target = items.get(request.id);
    if (!target || target.item.liked || account !== request.account || !visible(target.button)) {
      return {state:'changed',account};
    }
    target.button.click();
    return {state:'clicked',account};
  }
  return {state:'list', account, items:Array.from(items.values(),v => v.item).slice(0,300)};
})
