'use strict';

const paths = {
  steam: '<circle cx="15.7" cy="8.2" r="4.9"/><circle cx="15.7" cy="8.2" r="2.25"/><circle cx="7.9" cy="16.2" r="3.5"/><path d="M4.7 17.7 1 16m.4-4.5 7.5 3a1.9 1.9 0 1 1-1.6 3.4L4 16.5m6.9-8.3-4.4 4.9m4.6 4 5.4-4"/>',
  globe: '<circle cx="12" cy="12" r="9"/><ellipse cx="12" cy="12" rx="4" ry="9"/><path d="M3 12h18"/>',
  translate: '<path d="M3 6h12M9 3v3m3.5 0C12 11 8 15 3 17m2-8c1 3 3 5 6 6m1 6 4.5-11L21 21m-7-4h5"/>',
  expand: '<path d="M4 9V4h5m6 0h5v5m0 6v5h-5m-6 0H4v-5M4 4l5 5m11 11-5-5"/>',
  spark: '<path d="M12 2c0 6 4 10 10 10-6 0-10 4-10 10 0-6-4-10-10-10 6 0 10-4 10-10Z"/>',
  grid: '<rect x="3.5" y="3.5" width="6.5" height="6.5" rx="1.2"/><rect x="14" y="3.5" width="6.5" height="6.5" rx="1.2"/><rect x="3.5" y="14" width="6.5" height="6.5" rx="1.2"/><rect x="14" y="14" width="6.5" height="6.5" rx="1.2"/>',
  home: '<path d="m3 10 9-7 9 7M5 9v11h5v-6h4v6h5V9"/>',
  tools: '<path d="M4 6h16a1 1 0 0 1 1 1v12a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1ZM8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2M3 11h18M8 10v3m8-3v3"/>',
  left: '<path d="m14.5 5-7 7 7 7"/>',
  right: '<path d="m9.5 5 7 7-7 7"/>',
  clock: '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5v5l3 1.8"/>',
  stats: '<path d="M4 19.5h16M6 16v-4m6 4V8m6 8V4.5"/>',
  upload: '<path d="M12 15V4m-4 4 4-4 4 4M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/>',
  download: '<path d="M12 4v11m-4-4 4 4 4-4M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/>',
  settings: '<path d="m10 3-.6 2.1-1.9 1.1-2.1-.5-2 3.4 1.5 1.6v2.6l-1.5 1.6 2 3.4 2.1-.5 1.9 1.1.6 2.1h4l.6-2.1 1.9-1.1 2.1.5 2-3.4-1.5-1.6v-2.6l1.5-1.6-2-3.4-2.1.5-1.9-1.1L14 3z"/><circle cx="12" cy="12" r="2.7"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  minus: '<path d="M5 12h14"/>',
  square: '<rect x="5" y="5" width="14" height="14" rx="1.1"/>',
  restore: '<rect x="4.5" y="8" width="11.5" height="11.5" rx="1.1"/><path d="M8 7.5V5.6c0-.6.5-1.1 1.1-1.1h9.3c.6 0 1.1.5 1.1 1.1v9.3c0 .6-.5 1.1-1.1 1.1H17"/>',
  close: '<path d="m6 6 12 12M18 6 6 18"/>',
  search: '<circle cx="10.5" cy="10.5" r="5.6"/><path d="m15 15 4.2 4.2"/>',
  'folder-plus': '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2zM12 10.5v5M9.5 13h5"/>',
  folders: '<path d="M5 4h3l2 2h10a1 1 0 0 1 1 1v2M3 10a1 1 0 0 1 1-1h4l2 2h9a1 1 0 0 1 1 1v6a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z"/>',
  folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
  play: '<path d="M8.5 5.5 19 12 8.5 18.5z"/>',
  image: '<rect x="3.5" y="4.5" width="17" height="15" rx="2"/><circle cx="9" cy="9.5" r="1.5"/><path d="m4 17 4-3.5 3 2 4.2-4.6 5.3 4.7"/>',
  more: '<circle cx="5.5" cy="12" r=".8"/><circle cx="12" cy="12" r=".8"/><circle cx="18.5" cy="12" r=".8"/>',
  external: '<path d="M13 5h6v6m0-6-8 8m6 0v5a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1h5"/>',
  refresh: '<path d="M19.5 9a8 8 0 0 0-13.1-3L4 8.5m0-4v4h4m-3.5 6.5a8 8 0 0 0 13.1 3l2.4-2.5m0 4v-4h-4"/>',
  archive: '<path d="M4 8h16v11a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1zM3 4h18v4H3zm6 8h6"/>',
};

const $ = id => document.getElementById(id);
const content = $('content');
const search = $('library-search');
const importDialog = $('import-dialog');
const detailDialog = $('detail-dialog');
const status = $('status');
const native = window.chrome?.webview;
const calls = new Map();
let sequence = 0;
let state = { Games: [], AutoCover: true };
let view = 'home';
let sort = 'added';
let draft;
let detailId;
let statusTimer;
let openingFolder = false;
let refreshingLibrary = false;
let settingsSection = 'directories';
const lookingUp = new Set();
const coverQueue = [];
let covering = false;
let checkingHistory = false;
const checkedHistory = new Set();

document.addEventListener('pointerdown', () => { delete document.documentElement.dataset.keyboard; }, true);
document.addEventListener('keydown', () => { document.documentElement.dataset.keyboard = ''; }, true);

native?.addEventListener('message', ({data}) => {
  if (data.event === 'state') {
    setState(data.value);
    return;
  }
  if (data.event === 'notice') {notify(data.message);return;}
  if (data.event === 'backup') {
    notify(data.message);
    if ($('saves-dialog').open && typeof reloadSaves === 'function') reloadSaves(data.id);
    return;
  }
  if (data.event === 'playtime') {
    const totals = new Map(data.value.map(game => [game.Id, game.PlayedSeconds]));
    for (const game of [...state.Games, ...(state.PlayHistory || [])]) {
      if (totals.has(game.Id)) game.PlayedSeconds = totals.get(game.Id);
    }
    if (view === 'stats') updatePlaytime(totals);
    if (view === 'home' && typeof updateHome === 'function') updateHome(state.Games);
    const detailTime = $('detail-playtime');
    if (detailTime && totals.has(detailId)) detailTime.textContent = '累计游玩 ' + formatDuration(totals.get(detailId));
    return;
  }
  if (data.event === 'windowState') {
    const maximize = document.querySelector('[data-window=maximize]');
    const glyph = maximize.querySelector('[data-icon]');
    const label = data.value ? '还原窗口' : '最大化';
    maximize.title = label;
    maximize.setAttribute('aria-label', label);
    glyph.dataset.icon = data.value ? 'restore' : 'square';
    glyph.replaceChildren();
    icons(maximize);
    return;
  }
  if (data.event === 'refreshProgress') {
    const { done, total } = data.value;
    $('refresh-label').textContent = '检查海报 ' + done + '/' + total;
    const call = [...calls.values()].find(entry => entry.method === 'refresh');
    call?.renewTimeout();
    return;
  }
  const call = calls.get(data.id);
  if (!call) return;
  calls.delete(data.id);
  clearTimeout(call.timer);
  if (data.ok) call.resolve(data.value);
  else call.reject(new Error(data.error));
});

function invoke(method, args = {}) {
  if (!native) {
    if (method === 'state') return Promise.resolve(state);
    return Promise.reject(new Error('请在 GGamer 桌面应用中使用此功能。'));
  }
  const id = ++sequence;
  return new Promise((resolve, reject) => {
    const call = { resolve, reject, method };
    call.renewTimeout = () => {
      clearTimeout(call.timer);
      call.timer = setTimeout(() => {
        calls.delete(id);
        reject(new Error('操作超时，请重试。'));
      }, 300000);
    };
    call.renewTimeout();
    calls.set(id, call);
    native.postMessage({ id, method, args });
  });
}

function icons(root = document) {
  for (const element of root.querySelectorAll('i[data-icon]:empty')) {
    const svg = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">';
    element.innerHTML = svg + (paths[element.dataset.icon] || '') + '</svg>';
  }
}

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function icon(name) {
  const node = element('i');
  node.dataset.icon = name;
  return node;
}

function button(text, variant, action, iconName) {
  const node = element('button', variant);
  node.type = 'button';
  if (iconName) node.append(icon(iconName));
  if (text) node.append(document.createTextNode(text));
  node.addEventListener('click', action);
  return node;
}

function iconButton(label, glyph, action) {
  const node = button('', 'icon-button', action, glyph);
  node.setAttribute('aria-label', label);
  node.title = label;
  return node;
}

function notify(message) {
  clearTimeout(statusTimer);
  const host = [...document.querySelectorAll('dialog[open]')].at(-1) || document.body;
  if (status.parentElement !== host) host.append(status);
  status.textContent = message;
  status.dataset.visible = '';
  statusTimer = setTimeout(() => { delete status.dataset.visible; }, 3900);
}

async function runBusy(control, action) {
  if (control.disabled) return;
  control.disabled = true;
  try {
    await action();
  } catch (error) {
    notify(error.message);
  } finally {
    control.disabled = false;
  }
}

function shownGames() {
  const query = search.value.trim().normalize('NFKC').toLocaleLowerCase();
  const games = state.Games.filter(game =>
    (!query || [game.Title, game.Root].some(value => value.normalize('NFKC').toLocaleLowerCase().includes(query)))
  );
  if (sort === 'played') {
    games.sort((a, b) => (b.LastPlayed || '').localeCompare(a.LastPlayed || '') || b.Added.localeCompare(a.Added));
  } else if (sort === 'title') {
    games.sort((a, b) => a.Title.localeCompare(b.Title, 'zh-CN'));
  } else {
    games.sort((a, b) => b.Added.localeCompare(a.Added));
  }
  return games;
}

function setState(next) {
  const oldPoster = detailId && state.Games.find(game => game.Id === detailId)?.Poster;
  const old = state;
  state = next;
  const sameGames = old.Games.length === next.Games.length && old.Games.every((game,i) => game.Id === next.Games[i].Id);
  if (view === 'home' && typeof updateHome === 'function' && updateHome(next.Games)) {
    $('library-count').textContent = next.Games.length;
  } else if (sameGames && view === 'library' && next.Games.length && !search.value && sort === 'added') {
    const cards = new Map([...content.querySelectorAll('.game-card')].map(node => [node.dataset.gameId,node]));
    for (let i=0;i<next.Games.length;i++) {
      const game=next.Games[i], previous=old.Games[i], card=cards.get(game.Id);
      if (card && (game.Poster !== previous.Poster || game.Title !== previous.Title || game.Developer !== previous.Developer ||
          game.Exe !== previous.Exe || game.SteamInstalled !== previous.SteamInstalled || game.SteamAppId !== previous.SteamAppId)) {
        const replacement=makeGameCard(game);
        icons(replacement);
        card.replaceWith(replacement);
      }
    }
  } else if (!sameGames || !['tools','settings'].includes(view) || !content.childElementCount || view==='settings' && old.ScanFolders?.join()!==next.ScanFolders?.join()) render();
  const openGame = detailId && state.Games.find(game => game.Id === detailId);
  if (detailDialog.open && openGame && openGame.Poster !== oldPoster) {
    const nextPoster = poster(openGame);
    $('detail-content').querySelector('.poster')?.replaceWith(nextPoster);
    icons(nextPoster);
  }
}

function timestamp(value) {
  return new Intl.DateTimeFormat('zh-CN', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value));
}

function formatDuration(value) {
  const seconds = Math.max(0, Math.floor(Number(value) || 0));
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor(seconds / 60) % 60;
  if (hours) return hours + ' 小时 ' + minutes + ' 分钟';
  return minutes ? minutes + ' 分 ' + (seconds % 60) + ' 秒' : seconds + ' 秒';
}

function poster(game, isCard = false) {
  const node = element('div', 'poster');
  node.setAttribute('aria-hidden', 'true');
  let palette = 0;
  for (const char of game.Title) palette = (palette * 31 + char.codePointAt(0)) >>> 0;
  node.dataset.palette = palette % 4;
  const fallback = element('div', 'poster-fallback');
  fallback.append(icon('image'));
  if (!isCard) fallback.append(element('span', 'poster-fallback-title', game.Title));
  node.append(fallback);
  if (game.Poster) {
    const picture = element('img');
    picture.alt = '';
    picture.decoding = 'async';
    picture.draggable = false;
    picture.addEventListener('load', () => {
      if (picture.naturalWidth > picture.naturalHeight) node.dataset.landscape = '';
      node.dataset.hasImage = '';
    });
    picture.src = game.Poster;
    node.append(picture);
  }
  return node;
}

function makeGameCard(game) {
  const node = element('article', 'game-card');
  node.dataset.gameId = game.Id;
  const artwork = poster(game, true);
  artwork.removeAttribute('aria-hidden');
  artwork.setAttribute('role', 'button');
  artwork.tabIndex = 0;
  artwork.setAttribute('aria-label', '查看 ' + game.Title + ' 的详情');
  artwork.addEventListener('click', () => openDetail(game.Id));
  artwork.addEventListener('keydown', event => {
    if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); openDetail(game.Id); }
  });
  const body = element('div', 'card-overlay');
  const title = button(game.Title, 'card-title', () => openDetail(game.Id));
  title.title = game.Title;
  const hint = game.Developer || (game.SteamAppId ? 'Steam' : lookingUp.has(game.Id) ? '正在获取作品资料…' : !game.Exe ? '待选择启动程序' : '');
  const actions = element('div', 'card-actions');
  const canLaunch = !!(game.Exe || game.SteamAppId);
  const play = button(game.SteamAppId && !game.SteamInstalled ? '安装' : canLaunch ? '启动' : '选择程序', 'button primary', event => {
    if (canLaunch) runBusy(event.currentTarget, () => launch(game));
    else openDetail(game.Id);
  }, canLaunch ? 'play' : 'folder');
  actions.append(play, iconButton('游戏详情', 'more', () => openDetail(game.Id)));
  body.append(title);
  if (hint) body.append(element('p', 'card-meta', hint));
  body.append(actions);
  node.append(artwork, body);
  if (game.SteamAppId) {
    const badge = element('span','steam-badge');
    badge.append(icon('steam'),document.createTextNode('Steam'));
    node.append(badge);
  }
  return node;
}

function emptyBox(glyph, title, description) {
  const empty = element('section', 'plain-empty');
  empty.append(icon(glyph), element('h2', '', title));
  if (description) empty.append(element('p', '', description));
  return empty;
}

function render() {
  const sections = { home:'首页', library: '游戏库', stats: '游玩统计', tools:'实用工具', settings: '设置' };
  $('main').dataset.page = view;
  $('page-title').textContent = sections[view];
  $('library-count').textContent = state.Games.length;
  const hasLibrary = state.Games.length > 0;
  $('page-actions').hidden = view !== 'library';
  $('history-actions').hidden = view !== 'stats';
  $('steam-sync').hidden = !state.Games.some(game => game.SteamAppId);
  $('export-history').disabled = !historyEntries().length;
  search.closest('label').hidden = !hasLibrary;
  $('header-import').hidden = !hasLibrary;
  for (const nav of document.querySelectorAll('[data-view]')) {
    if (nav.dataset.view === view) nav.setAttribute('aria-current', 'page');
    else nav.removeAttribute('aria-current');
  }
  if (typeof stopHome === 'function') stopHome();
  content.replaceChildren();
  if (view === 'settings') renderSettings();
  else if (view === 'home') renderHome();
  else if (view === 'tools') renderTools();
  else if (view === 'stats') renderStats();
  else if (view === 'library' && !state.Games.length) {
    content.append($('empty-library').content.cloneNode(true));
    content.querySelector('[data-import]').addEventListener('click', chooseFolder);
  } else {
    const games = shownGames();
    if (!games.length) {
      content.append(emptyBox('search', '没有找到游戏', ''));
    } else {
      const toolbar = element('div', 'collection-toolbar');
      toolbar.append(element('span', 'collection-count', games.length + ' 部游戏'));
      if (view === 'library') {
        const order = element('select', 'field-input collection-sort');
        order.setAttribute('aria-label', '游戏排序');
        for (const [value, label] of [['added', '最近添加'], ['played', '最近游玩'], ['title', '名称排序']]) {
          const option = element('option', '', label);
          option.value = value;
          order.append(option);
        }
        order.value = sort;
        order.addEventListener('change', () => {
          sort = order.value;
          render();
          content.querySelector('.collection-sort')?.focus();
        });
        toolbar.append(order);
      }
      const grid = element('div', 'game-grid');
      for (const game of games) grid.append(makeGameCard(game));
      content.append(toolbar, grid);
    }
  }
  content.querySelector('[data-steam-import]')?.addEventListener('click', () => openSteam());
  content.setAttribute('aria-busy', 'false');
  icons(content);
}

function renderSettings() {
  const layout = element('div', 'settings-layout');
  const menu = element('nav', 'settings-menu');
  menu.setAttribute('aria-label', '设置栏目');
  menu.setAttribute('role', 'tablist');
  menu.setAttribute('aria-orientation', 'vertical');
  for (const [key, name] of [['directories','游戏目录'], ['utilities','实用工具'], ['data','本地数据']]) {
    const tab = button(name, 'settings-tab', () => { settingsSection=key; renderSettings(); icons(content); });
    tab.setAttribute('role','tab');
    tab.setAttribute('aria-selected', String(settingsSection === key));
    tab.id = 'settings-tab-' + key;
    tab.addEventListener('keydown', event => {
      if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;
      event.preventDefault();
      const tabs = [...menu.children];
      const selected = tabs[(tabs.indexOf(tab) + (event.key === 'ArrowDown' ? 1 : 2)) % tabs.length];
      selected.click();
      document.getElementById(selected.id)?.focus();
    });
    menu.append(tab);
  }
  const panel = element('section', 'setting-panel');
  panel.setAttribute('role','tabpanel');
  panel.setAttribute('aria-labelledby','settings-tab-' + settingsSection);
  if (settingsSection === 'directories') {
    const folders = (state.ScanFolders || []).map(path => ({ label: path, path }));
    const games = state.Games.map(game => ({ label: game.Title, path: game.SteamAppId && !game.SteamInstalled ? 'Steam · 未安装' : game.Root, id: game.Id }));
    panel.append(pathGroup('扫描目录', folders, '还没有扫描目录。', 'removeScanFolder'),
      pathGroup('已入库游戏', games, '还没有已入库的游戏。', 'remove'));
  } else if (settingsSection === 'data') {
    const row = element('div', 'setting-row');
    row.append(element('h2', '', '本地数据'), button('打开目录', 'button secondary',
      event => runBusy(event.currentTarget, () => invoke('dataFolder')), 'folder'));
    panel.append(row);
  } else renderToolSettings(panel);
  layout.append(menu, panel);
  content.replaceChildren(layout);
}

function pathGroup(title, entries, empty, method) {
  const group = element('section', 'path-group');
  const heading = element('h3', '', title);
  heading.tabIndex = -1;
  group.append(heading);
  if (!entries.length) {
    group.append(element('p', 'field-note', empty));
    return group;
  }
  const list = element('ul', 'path-list');
  const isGame = method === 'remove';
  for (const entry of entries) {
    const item = element('li', 'path-row');
    const description = element('div', 'path-description');
    if (isGame) description.append(element('strong', 'path-title', entry.label));
    description.append(element('p', 'field-note', entry.path));
    const actions = element('div', 'path-actions');
    const remove = button(isGame ? '移出游戏库' : '停止扫描', 'button secondary', () => {
      const cancel = button('取消', 'button secondary', () => {
        actions.replaceChildren(remove);
        remove.focus();
      });
      const confirm = button('确认移除', 'button secondary danger', event => runBusy(event.currentTarget, async () => {
        const next = await invoke(method, isGame ? { id: entry.id } : { path: entry.path });
        setState(next);
        if (view === 'settings') {
          const index = isGame ? 1 : 0;
          content.querySelectorAll('.path-group h3')[index]?.focus();
        }
        notify(isGame ? '已移出游戏库' : '已停止扫描此目录');
      }));
      actions.replaceChildren(cancel, confirm);
      cancel.focus();
    });
    remove.setAttribute('aria-label', (isGame ? '移出游戏库：' : '停止扫描：') + entry.label);
    actions.append(remove);
    item.append(description, actions);
    list.append(item);
  }
  group.append(list);
  return group;
}

function historyEntries() {
  const active = state.Games.filter(game => game.LastPlayed || game.LaunchCount > 0 || game.PlayedSeconds > 0);
  return active.concat((state.PlayHistory || []).filter(game => game.LastPlayed || game.LaunchCount > 0 || game.PlayedSeconds > 0));
}

function historyTitle(game, className) {
  if (state.Games.some(entry => entry.Id === game.Id)) return button(game.Title, className, () => openDetail(game.Id));
  return element('span', className, game.Title);
}

const steamFallbackSeconds = 20 * 60 * 60;

function referenceLabel(game) {
  if (game.ReferenceMinutes > 0) return '参考 ' + formatDuration(game.ReferenceMinutes * 60);
  return game.SteamAppId ? '默认 20 小时' : '暂无参考时长';
}

function paintProgress(row, game) {
  const seconds = game.PlayedSeconds || 0;
  const fallback = !!game.SteamAppId && !(game.ReferenceMinutes > 0);
  const max = fallback ? steamFallbackSeconds : (game.ReferenceMinutes || 0) * 60;
  const scale = row.querySelector('.recent-reference');
  const label = referenceLabel(game);
  scale.textContent = label;
  scale.toggleAttribute('data-default',fallback);
  const source = {nextmoe:'鲲 Galgame',vndb:'VNDB',erogamescape:'批评空间',howlongtobeat:'HowLongToBeat'};
  scale.title = fallback ? '未取得参考时长，暂按 20 小时显示' :
    max > 0 ? source[game.ReferenceSite] || '鲲 Galgame 作品资料' : '';
  let bar = row.querySelector('.recent-progress');
  if (max <= 0) {
    bar.setAttribute('aria-hidden','true');
    return;
  }
  if (bar.tagName !== 'PROGRESS') {
    const next = element('progress','recent-progress');
    bar.replaceWith(next);
    bar = next;
  }
  bar.max = max;
  bar.value = Math.min(seconds,max);
  bar.toggleAttribute('data-exceeded',seconds > max);
  bar.setAttribute('aria-label',game.Title + ' 的游玩进度');
  bar.setAttribute('aria-valuetext',formatDuration(seconds) + '，' + label +
    (seconds > max ? fallback ? '，已超过默认时长' : '，已超过参考时长' : ''));
}

function updatePlaytime(totals) {
  const games = historyEntries();
  const summary = content.querySelector('.stats-summary dd');
  if (!summary) {render();return;}
  summary.textContent = formatDuration(games.reduce((total,g)=>total+(g.PlayedSeconds||0),0));
  const byId = new Map(games.map(game => [game.Id, game]));
  for (const row of content.querySelectorAll('.recent-entry')) {
    const game = byId.get(row.dataset.gameId);
    if (!game || !totals.has(game.Id)) continue;
    const time = row.querySelector('.recent-time strong');
    const formatted = formatDuration(game.PlayedSeconds);
    if (time.textContent !== formatted) time.textContent = formatted;
    paintProgress(row, game);
  }
}

function renderStats() {
  const games = historyEntries().sort((a, b) => (b.LastPlayed || '').localeCompare(a.LastPlayed || ''));
  if (!games.length) {
    content.append(emptyBox('clock', '还没有游玩记录', '启动游戏后会在这里显示。'));
    return;
  }
  const summary = element('dl', 'stats-summary');
  const totals = [
    ['累计游玩', formatDuration(games.reduce((total, game) => total + (game.PlayedSeconds || 0), 0))],
    ['启动次数', games.reduce((total, game) => total + (game.LaunchCount || 0), 0) + ' 次'],
    ['已统计游戏', games.length + ' 部'],
  ];
  for (const [label, value] of totals) {
    const metric = element('div', 'stats-metric');
    metric.append(element('dt', '', label), element('dd', '', value));
    summary.append(metric);
  }
  const list = element('ul', 'recent-list');
  for (const game of games) {
    const row = element('li', 'recent-entry');
    row.dataset.gameId = game.Id;
    const metrics = element('div', 'recent-metrics');
    const name = element('h2', 'recent-heading');
    name.append(historyTitle(game, 'recent-title'));
    const time = element('div', 'recent-time');
    time.append(element('span', 'recent-label', '累计游玩'), element('strong', '', formatDuration(game.PlayedSeconds)));
    const scale = element('span','recent-reference');
    const bar = element('div','recent-progress recent-progress-empty');
    const meta = element('div', 'recent-meta');
    if (game.SteamAppId) meta.append(element('span','steam-credit',game.SteamHasTime && game.SteamSeconds!==game.PlayedSeconds ? 'Steam · ' + formatDuration(game.SteamSeconds) : 'Steam'));
    if (game.LaunchCount || !game.SteamAppId) meta.append(element('span', '', (game.LaunchCount || 0) + (game.SteamAppId ? ' 次从 GGamer 启动' : ' 次启动')));
    if (game.LastPlayed) meta.append(element('span', '', '最近游玩 ' + timestamp(game.LastPlayed)));
    if (!state.Games.some(entry => entry.Id === game.Id)) meta.append(element('span', '', '历史记录'));
    meta.append(scale);
    metrics.append(name, time, bar, meta);
    row.append(poster(game, true), metrics);
    paintProgress(row,game);
    list.append(row);
  }
  content.append(summary, list);
  loadHistoryReferences();
}

async function loadHistoryReferences() {
  if (checkingHistory || !native) return;
  checkingHistory = true;
  try {
    for (const record of state.PlayHistory || []) {
      if (record.SteamAppId || record.ReferenceChecked || checkedHistory.has(record.Id)) continue;
      checkedHistory.add(record.Id);
      try { await invoke('historyReference', { id: record.Id }); }
      catch { /* Show the recorded duration even if the catalog cannot be reached. */ }
    }
  } finally {
    checkingHistory = false;
  }
}

async function chooseFolder(event) {
  if (openingFolder) return;
  openingFolder = true;
  const control = event.currentTarget;
  control.disabled = true;
  content.setAttribute('aria-busy', 'true');
  try {
    const result = await invoke('scan');
    if (!result) return;
    draft = result;
    renderImport();
    importDialog.showModal();
  } catch (error) {
    notify(error.message);
  } finally {
    control.disabled = false;
    openingFolder = false;
    content.setAttribute('aria-busy', 'false');
  }
}

function exeSelect(candidates, current) {
  const select = element('select', 'field-input');
  select.setAttribute('aria-label', '启动程序');
  const none = element('option', '', '稍后选择');
  none.value = '';
  select.append(none);
  for (const candidate of candidates) {
    const option = element('option', '', candidate.Label + (candidate.Recommended ? '（推荐）' : ''));
    option.value = candidate.Path;
    select.append(option);
  }
  select.value = current || '';
  return select;
}

function renderImport() {
  const options = $('import-options');
  options.replaceChildren();
  $('import-description').textContent = '找到 ' + draft.Items.length + ' 个可导入目录';
  if (draft.Limited) options.append(element('p', 'field-note', '部分目录无法访问，或扫描范围已达到上限。可以选取更具体的游戏文件夹。'));
  draft.Items.forEach((item, index) => {
    const row = element('div', 'import-option');
    const head = element('div', 'import-option-head');
    const check = element('input', 'setting-check');
    check.type = 'checkbox';
    check.checked = item.Checked;
    check.setAttribute('aria-label', '导入 ' + item.Title);
    check.addEventListener('change', () => {
      item.Checked = check.checked;
      $('import-confirm').disabled = !draft.Items.some(entry => entry.Checked);
    });
    const copy = element('div');
    copy.append(element('p', 'import-option-title', item.Title), element('p', 'field-note', item.Root));
    head.append(check, copy);
    const input = element('input', 'field-input');
    input.maxLength = 140;
    input.value = item.Title;
    input.setAttribute('aria-label', '游戏名称 ' + (index + 1));
    input.addEventListener('input', () => { item.Title = input.value; });
    const picker = element('div', 'inline-form');
    let select = exeSelect(item.Candidates, item.Exe);
    function update() {
      select.addEventListener('change', () => { item.Exe = select.value; });
    }
    update();
    picker.append(select, button('浏览…', 'button secondary', event => runBusy(event.currentTarget, async () => {
      const candidate = await invoke('browseDraftExe', { index });
      if (!candidate) return;
      if (!item.Candidates.some(entry => entry.Path === candidate.Path)) item.Candidates.push(candidate);
      item.Exe = candidate.Path;
      const next = exeSelect(item.Candidates, item.Exe);
      select.replaceWith(next);
      select = next;
      update();
    })));
    row.append(head, input, picker);
    options.append(row);
  });
  $('import-confirm').disabled = !draft.Items.some(item => item.Checked);
  icons(options);
}

$('import-form').addEventListener('submit', event => {
  event.preventDefault();
  runBusy($('import-confirm'), async () => {
    const items = draft.Items.flatMap((item, index) => item.Checked ? [{ index, title: item.Title.trim(), exe: item.Exe }] : []);
    if (!items.length) return;
    if (items.some(item => !item.title)) throw new Error('请填写已选游戏的名称。');
    const result = await invoke('add', { items });
    importDialog.close();
    setState(result.State);
    if (result.Added.length) notify('已添加 ' + result.Added.length + ' 部游戏');
    else notify('所选目录已在游戏库中。');
    if (state.AutoCover) autoCovers(result.Added);
  });
});

$('track-folder').addEventListener('click', event => runBusy(event.currentTarget, async () => {
  const result = await invoke('track');
  importDialog.close();
  setState(result.State);
  notify('已添加扫描目录');
}));

async function refreshLibrary() {
  const control = $('refresh-library');
  if (refreshingLibrary) return;
  refreshingLibrary = true;
  control.disabled = true;
  $('refresh-label').textContent = '正在扫描…';
  try {
    const result = await invoke('refresh');
    setState(result.State);
    const summary = ['新增 ' + result.Added + ' 部', '检查 ' + result.Checked + ' 张海报'];
    if (result.Updated) summary.push('更新 ' + result.Updated + ' 张');
    if (result.Fallback) summary.push('默认封面 ' + result.Fallback + ' 张');
    if (result.Failed) summary.push(result.Failed + ' 张暂未完成');
    if (result.IncompleteFolders) summary.push(result.IncompleteFolders + ' 个目录未完整扫描');
    if (!result.Checked && !state.ScanFolders?.length) notify('请先添加游戏或扫描目录。');
    else notify(summary.join(' · '));
  } catch (error) {
    notify(error.message);
  } finally {
    refreshingLibrary = false;
    control.disabled = false;
    $('refresh-label').textContent = '一键刷新';
  }
}

async function autoCovers(ids) {
  for (const id of ids) {
    if (lookingUp.has(id)) continue;
    lookingUp.add(id);
    coverQueue.push(id);
  }
  if (!coverQueue.length) return;
  if (covering) return;
  covering = true;
  let updated = 0;
  while (coverQueue.length) {
    const id = coverQueue.shift();
    try {
      const result = state.AutoCover && !refreshingLibrary && await invoke('autoCover', { id });
      if (result) updated++;
    } catch {
      // The individual game still has its manual cover search.
    } finally {
      lookingUp.delete(id);
      if (view === 'library') {
        const row = content.querySelector('[data-game-id="'+CSS.escape(id)+'"]');
        const meta = row?.querySelector('.card-meta');
        if (meta?.textContent === '正在获取作品资料…') meta.remove();
      }
    }
  }
  covering = false;
  if (updated) notify('已补全 ' + updated + ' 张海报');
}

function pendingCovers() {
  return state.Games.filter(game => !game.SteamAppId && (game.NeedsMainCover || !game.DeveloperChecked || !game.ReferenceChecked)).map(game => game.Id);
}

function openDetail(id) {
  detailId = id;
  renderDetail();
  if (!detailDialog.open) detailDialog.showModal();
}

function detailSection(title) {
  const node = element('section', 'detail-section');
  node.append(element('h3', '', title));
  return node;
}

function renderDetail() {
  const game = state.Games.find(entry => entry.Id === detailId);
  if (!game) return;
  const pane = $('detail-content');
  $('detail-title').textContent = game.Title;
  const local = detailSection(game.SteamAppId ? 'Steam · ' + game.SteamAppId : '本地游戏');
  if (game.SteamAppId) {
    local.append(element('p','field-note',game.SteamInstalled ? game.Root : '尚未安装'));
    if (game.SteamTags?.length) local.append(element('p','field-note',game.SteamTags.join(' · ')));
    if (game.SteamHasTime) local.append(element('p','field-note','Steam 时长 ' + formatDuration(game.SteamSeconds)));
    const reference = element('p','field-note',referenceLabel(game));
    reference.id = 'detail-reference';
    local.append(reference);
  } else local.append(element('p', 'field-note', game.Root), element('p', 'field-note', game.Exe || '尚未选择启动程序'));
  const playtime = element('p', 'field-note detail-playtime', '累计游玩 ' + formatDuration(game.PlayedSeconds));
  playtime.id = 'detail-playtime';
  local.append(playtime);
  const actions = element('div', 'detail-buttons');
  if (game.Exe || game.SteamAppId) actions.append(button(game.SteamAppId && !game.SteamInstalled ? '在 Steam 安装' : '启动', 'button primary', event => runBusy(event.currentTarget, () => launch(game)), 'play'));
  if (!game.SteamAppId || game.SteamInstalled) actions.append(button('管理存档', 'button secondary', () => openSaves(game.Id), 'archive'));
  if (!game.SteamAppId) actions.append(button('选择程序', 'button secondary', event => runBusy(event.currentTarget, async () => {
      const next = await invoke('changeExe', { id: game.Id });
      if (next) {
        setState(next);
        renderDetail();
        notify('启动程序已更新');
      }
    }), 'folder'));
  if (!game.SteamAppId || game.SteamInstalled) actions.append(
    button('打开文件夹', 'button secondary', event => runBusy(event.currentTarget, () => invoke('openGameFolder', { id: game.Id })), 'external')
  );
  local.append(actions);
  const label = element('label', 'field-label', '显示名称');
  label.htmlFor = 'edited-title';
  const title = element('input', 'field-input');
  title.id = 'edited-title';
  title.maxLength = 140;
  title.value = game.Title;
  const titleForm = element('form', 'inline-form');
  const save = element('button', 'button secondary', '保存');
  titleForm.append(title, save);
  titleForm.addEventListener('submit', event => {
    event.preventDefault();
    runBusy(save, async () => {
      setState(await invoke('rename', { id: game.Id, title: title.value }));
      renderDetail();
      if (game.SteamAppId) queueSteamReferences();
      notify('名称已更新');
      if (state.AutoCover && !game.Poster) autoCovers([game.Id]);
    });
  });
  local.append(label, titleForm);

  const cover = detailSection('海报');
  const field = element('div', 'field-row');
  const query = element('input', 'field-input');
  query.id = 'cover-query';
  query.setAttribute('aria-label','搜索海报');
  query.maxLength = 140;
  query.value = game.KunQuery || game.Title;
  const form = element('form', 'inline-form');
  const submit = element('button', 'button primary', '查找海报');
  form.append(query, submit);
  const results = element('div', 'matches');
  results.setAttribute('aria-live', 'polite');
  form.addEventListener('submit', event => {
    event.preventDefault();
    runBusy(submit, async () => {
      results.replaceChildren(element('p', 'field-note', '正在搜索鲲 Galgame…'));
      let matches;
      try {
        matches = await invoke('findCovers', { query: query.value });
      } catch (error) {
        results.replaceChildren(element('p', 'field-note', error.message));
        return;
      }
      results.replaceChildren();
      if (!matches.length) results.append(element('p', 'field-note', '未找到匹配的作品。试试游戏的原名或译名。'));
      for (const candidate of matches) {
        const match = button('', 'match-button', event => runBusy(event.currentTarget, async () => {
          setState(await invoke('applyCover', { id: game.Id, kunId: candidate.Id, query: query.value.trim() }));
          renderDetail();
          notify('海报已更新');
        }), 'image');
        const text = element('span', 'match-label', candidate.Title);
        if (candidate.Alias && candidate.Alias !== candidate.Title) text.append(element('span', '', candidate.Alias));
        match.append(text, element('span', 'field-note', '使用'));
        results.append(match);
      }
      icons(results);
    });
  });
  field.append(form, results);
  cover.append(field, button('选择本地图片', 'button secondary', event => runBusy(event.currentTarget, async () => {
    const next = await invoke('localCover', { id: game.Id });
    if (next) {
      setState(next);
      renderDetail();
      notify('海报已更新');
    }
  }), 'image'));
  const remove = button('从游戏库移除', 'detail-link danger', event => runBusy(event.currentTarget, async () => {
    const next = await invoke('remove', { id: game.Id });
    detailDialog.close();
    setState(next);
    notify('已从游戏库移除');
  }));
  const footer = element('div', 'detail-section');
  footer.append(remove);
  pane.replaceChildren(poster(game), local, cover, footer);
  icons(pane);
}

async function launch(game) {
  setState(await invoke('launch', { id: game.Id }));
  notify(game.SteamAppId ? '已在 Steam 中打开 ' + game.Title : '已启动 ' + game.Title);
}

for (const nav of document.querySelectorAll('[data-view]')) {
  nav.addEventListener('click', () => {
    if (view === nav.dataset.view) return;
    view = nav.dataset.view;
    search.value = '';
    $('main').scrollTop = 0;
    render();
    if (typeof glassTransition === 'function') glassTransition();
    if (view === 'stats') syncSteam(true);
  });
}
search.addEventListener('input', render);
$('header-import').addEventListener('click', chooseFolder);
$('refresh-library').addEventListener('click', refreshLibrary);
$('export-history').addEventListener('click', event => runBusy(event.currentTarget, async () => {
  const count = await invoke('exportHistory');
  if (count !== null) notify('已导出 ' + count + ' 条游玩记录');
}));
$('import-history').addEventListener('click', event => runBusy(event.currentTarget, async () => {
  const result = await invoke('importHistory');
  if (!result) return;
  checkedHistory.clear();
  setState(result.State);
  notify('已合并 ' + result.Imported + ' 条游玩记录');
}));
for (const close of document.querySelectorAll('[data-close]')) {
  close.addEventListener('click', () => $(close.dataset.close).close());
}
for (const dialog of document.querySelectorAll('dialog')) {
  dialog.addEventListener('pointerdown', event => {
    if (event.target !== dialog) return;
    const box = dialog.getBoundingClientRect();
    if (event.clientX < box.left || event.clientX > box.right || event.clientY < box.top || event.clientY > box.bottom) dialog.close();
  });
  dialog.addEventListener('close', () => {
    if (status.parentElement === dialog) {
      delete status.dataset.visible;
      document.body.append(status);
    }
  });
}
detailDialog.addEventListener('close', () => { detailId = undefined; });
for (const control of document.querySelectorAll('[data-window]')) {
  control.addEventListener('click', () => native?.postMessage({ method: 'window', args: { action: control.dataset.window } }));
}
// WebView2 uses the draggable region when the native window exposes it.
if (!native) $('window-controls').hidden = true;

icons();
window.addEventListener('DOMContentLoaded', () => invoke('state').then(next => {
  setState(next);
  if (state.AutoCover) autoCovers(pendingCovers());
  syncSteam(true).finally(() => queueSteamReferences());
}).catch(error => {
  content.setAttribute('aria-busy', 'false');
  content.replaceChildren(emptyBox('folder', '无法加载游戏库', error.message));
  icons(content);
}));
