'use strict';

const steamDialog = $('steam-dialog');
let steamItems = [];
let steamSelection = new Set();
let steamReading = false;
let steamSaving = false;
let steamVersion = 0;

function steamButtonText(game) {
  return game.SteamAppId ? (game.SteamInstalled ? '启动游戏' : '在 Steam 安装') : game.Exe ? '启动游戏' : '选择启动程序';
}

function steamFilter() {
  const query = $('steam-search').value.trim().normalize('NFKC').toLowerCase();
  return steamItems.filter(entry => !query || [entry.Title, entry.Original, entry.AppId, entry.Developer, ...(entry.Tags || [])]
    .some(value => String(value || '').normalize('NFKC').toLowerCase().includes(query)));
}

function updateSteamSelection() {
  const available = steamFilter().filter(entry => !entry.Added);
  $('steam-all').textContent = available.length && available.every(entry => steamSelection.has(entry.AppId)) ? '取消全选' : '全选';
  $('steam-all').disabled = !available.length || steamSaving || steamReading;
  $('steam-confirm').textContent = steamSaving ? '正在添加…' : '添加所选' + (steamSelection.size ? ' · ' + steamSelection.size : '');
  $('steam-confirm').disabled = !steamSelection.size || steamSaving || steamReading;
  $('steam-browse').disabled = steamSaving || steamReading;
}

function drawSteamList() {
  const list = $('steam-list');
  const visible = steamFilter();
  const group = document.createDocumentFragment();
  let lastSection;
  for (const entry of visible) {
    const section = entry.Suggested ? '建议' : entry.Installed ? '已安装' : '未安装 · 本机有记录';
    if (section !== lastSection) {
      lastSection = section;
      const heading = element('h3','steam-group',section);
      if (entry.Suggested) {
        heading.classList.add('steam-suggested');
        heading.prepend(icon('spark'));
      }
      group.append(heading);
    }
    const label = element('label','steam-item');
    const check = element('input','setting-check');
    check.type = 'checkbox';
    check.checked = entry.Added || steamSelection.has(entry.AppId);
    check.disabled = entry.Added || steamSaving;
    check.setAttribute('aria-label',entry.Title);
    check.addEventListener('change', () => {
      if (check.checked) steamSelection.add(entry.AppId);
      else steamSelection.delete(entry.AppId);
      updateSteamSelection();
    });
    const copy = element('div','steam-copy');
    copy.append(element('strong','',entry.Title));
    const notes = [entry.Developer];
    if (entry.Suggested && !entry.Installed) notes.push('未安装');
    if (notes.some(Boolean)) copy.append(element('span','field-note',notes.filter(Boolean).join(' · ')));
    if (entry.Tags?.length) {
      const tags = element('span','steam-genres');
      for (const text of entry.Tags) tags.append(element('span','',text));
      copy.append(tags);
    }
    label.append(check,copy,element('span','steam-time', entry.Added ? '已入库' :
      entry.HasTime ? formatDuration(entry.PlayedSeconds) : '暂无时长'));
    group.append(label);
  }
  if (!visible.length) group.append(element('p','steam-empty',steamItems.length ? '没有匹配的游戏' : '没有找到可导入的游戏'));
  list.replaceChildren(group);
  icons(list);
  updateSteamSelection();
}

async function openSteam(browse = false) {
  if (steamReading || steamSaving) return;
  const version = ++steamVersion;
  steamReading = true;
  if (!steamDialog.open) steamDialog.showModal();
  $('steam-summary').textContent = '正在读取本机 Steam 库…';
  updateSteamSelection();
  try {
    const result = await invoke(browse ? 'steam.browse' : 'steam.list');
    if (steamVersion !== version) return;
    if (result) {
      steamItems = result.Games;
      steamSelection.clear();
      $('steam-search').value = '';
      $('steam-list').scrollTop = 0;
      drawSteamList();
    }
    $('steam-summary').textContent = steamItems.filter(entry => entry.Installed).length + ' 部已安装 · ' +
      (result?.HasProfile === false ? '未找到本机游玩记录' : '共 ' + steamItems.length + ' 部');
    $('steam-search').focus();
  } catch (error) {
    if (steamVersion === version) $('steam-summary').textContent = error.message;
  } finally {
    if (steamVersion === version) {steamReading = false; updateSteamSelection();}
  }
}

$('steam-library').addEventListener('click', () => openSteam());
$('steam-browse').addEventListener('click', () => openSteam(true));
$('steam-search').addEventListener('input', () => {drawSteamList(); $('steam-list').scrollTop = 0;});
$('steam-all').addEventListener('click', () => {
  const visible = steamFilter().filter(entry => !entry.Added);
  const uncheck = visible.every(entry => steamSelection.has(entry.AppId));
  for (const entry of visible) {
    if (uncheck) steamSelection.delete(entry.AppId);
    else steamSelection.add(entry.AppId);
  }
  drawSteamList();
});
$('steam-confirm').addEventListener('click', async () => {
  if (!steamSelection.size || steamSaving) return;
  steamSaving = true;
  updateSteamSelection();
  steamDialog.querySelector('[data-close]').disabled = true;
  $('steam-search').disabled = true;
  $('steam-list').inert = true;
  try {
    const result = await invoke('steam.add',{ids:[...steamSelection]});
    steamDialog.close();
    setState(result.State);
    queueSteamReferences();
    notify('已添加 ' + result.Added + ' 部 Steam 游戏');
  } catch (error) {notify(error.message);}
  finally {
    steamSaving = false;
    steamDialog.querySelector('[data-close]').disabled = false;
    $('steam-search').disabled = false;
    $('steam-list').inert = false;
    updateSteamSelection();
  }
});
steamDialog.addEventListener('cancel', event => {if (steamSaving) event.preventDefault();});
steamDialog.addEventListener('pointerdown', event => {
  if (steamSaving && event.target === steamDialog) event.stopImmediatePropagation();
},true);
steamDialog.addEventListener('close', () => {
  steamVersion++;
  steamReading = false;
  steamItems = [];
  steamSelection.clear();
  $('steam-list').replaceChildren();
  $('steam-search').value = '';
});
async function syncSteam(quiet = false) {
  if (!state.Games.some(game => game.SteamAppId)) return;
  try {
    const result = await invoke('steam.sync');
    if (result.Changed) setState(result.State);
    if (!quiet && !result.Busy) queueSteamReferences(true);
    if (!quiet) notify(result.Busy ? '正在同步 Steam' : result.HasProfile ?
      '已读取 ' + result.Count + ' 部游戏的 Steam 时长' : '本机暂无对应的 Steam 账号记录');
  } catch (error) {if (!quiet) notify(error.message);}
}
$('steam-sync').addEventListener('click',event => runBusy(event.currentTarget,() => syncSteam()));

// Two requests at a time keep imports responsive and avoid refreshing every poster on completion.
const referenceQueue = new Map();
const checkingReferences = new Set();
function queueSteamReferences(force = false) {
  if (!native) return;
  const records = state.Games.concat(state.PlayHistory || []);
  for (const record of records) {
    if (!record.SteamAppId || checkingReferences.has(record.Id)) continue;
    const age = Date.now() - Date.parse(record.SteamReferenceCheckedAt);
    const validFor = (record.ReferenceMinutes > 0 ? 30 : 7) * 86400000;
    if (!force && age >= 0 && age < validFor) continue;
    referenceQueue.set(record.Id,force || referenceQueue.get(record.Id) || false);
  }
  pumpSteamReferences();
}

function pumpSteamReferences() {
  while (referenceQueue.size && checkingReferences.size < 2) {
    const [id,force] = referenceQueue.entries().next().value;
    referenceQueue.delete(id);
    checkingReferences.add(id);
    invoke('steam.reference',{id,force}).then(update => {
      if (!update) return;
      const record = state.Games.concat(state.PlayHistory || []).find(item => item.Id === id);
      if (!record) return;
      Object.assign(record,update);
      if (view === 'stats') {
        const row = content.querySelector('[data-game-id="' + CSS.escape(id) + '"]');
        if (row) paintProgress(row,record);
      }
      if (detailId === id && $('detail-reference')) $('detail-reference').textContent = referenceLabel(record);
    }).catch(() => {
      // Keep a cached result or the 20-hour display scale. A later sync retries network failures.
    }).finally(() => {
      checkingReferences.delete(id);
      pumpSteamReferences();
    });
  }
}
