'use strict';

const savesDialog = $('saves-dialog');
const savesContent = $('saves-content');
let savesId;
let saveBusy = false;
let saveVersion = 0;

async function openSaves(id) {
  savesId = id;
  $('saves-game-title').textContent = state.Games.find(game => game.Id === id)?.Title || '';
  savesContent.replaceChildren(element('p', 'field-note', '正在读取存档…'));
  savesDialog.showModal();
  await reloadSaves(id);
}

async function reloadSaves(id) {
  if (!savesDialog.open || savesId !== id || saveBusy) return;
  const version = ++saveVersion;
  try {
    const data = await invoke('saves.status', { id });
    if (version === saveVersion && savesDialog.open && savesId === id) renderSaves(data);
  } catch (error) {
    if (version === saveVersion) savesContent.replaceChildren(element('p', 'field-note', error.message));
  }
}

async function saveAction(method, args = {}) {
  if (saveBusy) return;
  saveBusy = true;
  const controls = [...savesDialog.querySelectorAll('button, input')];
  for (const control of controls) control.disabled = true;
  savesContent.setAttribute('aria-busy', 'true');
  try {
    const data = await invoke(method, { id: savesId, ...args });
    if (data?.Config && savesDialog.open) renderSaves(data);
    if (method === 'saves.backup') notify('存档已备份');
    if (method === 'saves.restore') notify('已恢复，恢复前的版本已备份');
    if (method === 'saves.export' && data === true) notify('备份已导出');
  } catch (error) {
    notify(error.message);
  } finally {
    saveBusy = false;
    savesContent.setAttribute('aria-busy', 'false');
    for (const control of controls) control.disabled = false;
  }
}

function renderSaves(data) {
  const config = data.Config;
  const sources = element('section', 'save-section');
  sources.append(element('h3', '', '存档位置'));
  if (!config.Sources.length) sources.append(element('p', 'field-note', '选择游戏使用的存档目录或单个存档文件。'));
  for (const source of config.Sources) {
    const row = element('div', 'save-source');
    const info = element('div', 'save-source-info');
    info.append(element('p', 'field-note', source.Path));
    if (!source.Exists) info.append(element('p', 'field-note danger', '此位置暂时不存在'));
    row.append(info, button('移除', 'button secondary', () => saveAction('saves.removeSource', { path: source.Path })));
    sources.append(row);
  }
  const add = element('div', 'detail-buttons');
  add.append(
    button('添加目录', 'button secondary', () => saveAction('saves.addFolder'), 'folder-plus'),
    button('添加文件', 'button secondary', () => saveAction('saves.addFile'), 'plus')
  );
  sources.append(add);
  if (data.Suggestions.length) {
    const suggestions = element('div', 'save-suggestions');
    suggestions.append(element('p', 'field-label', '发现可能的存档位置'));
    for (const source of data.Suggestions) {
      const row = element('div', 'save-source');
      row.append(element('p', 'field-note save-source-info', source.Path),
        button('使用', 'button secondary', () => saveAction('saves.addSuggested', { path: source.Path })));
      suggestions.append(row);
    }
    sources.append(suggestions);
  }
  const auto = element('label', 'save-auto');
  const toggle = element('input', 'setting-check');
  toggle.type = 'checkbox';
  toggle.checked = config.AutoBackup;
  toggle.addEventListener('change', () => saveAction('saves.auto', { enabled: toggle.checked }));
  auto.append(toggle, document.createTextNode('游戏退出后自动备份'));
  const actions = element('div', 'detail-buttons');
  const backup = button('立即备份', 'button primary', () => saveAction('saves.backup'), 'archive');
  backup.disabled = !config.Sources.length;
  actions.append(backup, button('导入 ZIP', 'button secondary', () => saveAction('saves.import'), 'upload'),
    button('打开备份目录', 'button secondary', () => saveAction('saves.open'), 'folder'));
  const versions = element('section', 'save-section');
  const heading = element('div', 'save-heading');
  heading.append(element('h3', '', '本地备份'), element('span', 'field-note', data.Snapshots.length + ' 个版本'));
  versions.append(heading);
  if (!data.Snapshots.length) versions.append(element('p', 'field-note', '备份后会在这里显示可恢复的版本。'));
  if (data.Unreadable) versions.append(element('p', 'field-note danger', data.Unreadable + ' 份备份无法读取，可在备份目录中检查。'));
  for (const snapshot of data.Snapshots) {
    const row = element('article', 'save-snapshot');
    const info = element('div');
    const bytes = snapshot.Size > 1024 * 1024 ? (snapshot.Size / 1024 / 1024).toFixed(1) + ' MB' : Math.max(1, Math.round(snapshot.Size / 1024)) + ' KB';
    info.append(element('h4', '', timestamp(snapshot.Created)), element('p', 'field-note', snapshot.Reason + ' · ' + snapshot.Files + ' 个文件 · ' + bytes));
    const options = element('div', 'detail-buttons');
    const restore = button('恢复此版本', 'button secondary', () => {
      const confirmation = element('div', 'save-confirm');
      confirmation.append(element('p', 'field-note', '将当前存档替换为此版本，恢复前会先备份当前状态。'));
      const choices = element('div', 'detail-buttons');
      choices.append(button('取消', 'button secondary', () => { confirmation.replaceWith(options); restore.focus(); }),
        button('确认恢复', 'button primary', () => saveAction('saves.restore', { snapshot: snapshot.Id })));
      confirmation.append(choices);
      options.replaceWith(confirmation);
      choices.firstElementChild.focus();
    });
    options.append(restore, button('导出 ZIP', 'button secondary', () => saveAction('saves.export', { snapshot: snapshot.Id }), 'download'));
    row.append(info, options);
    versions.append(row);
  }
  savesContent.replaceChildren(sources, auto, actions, versions);
  icons(savesContent);
}

savesDialog.addEventListener('cancel', event => { if (saveBusy) event.preventDefault(); });
savesDialog.addEventListener('pointerdown', event => {
  if (saveBusy && event.target === savesDialog) event.stopImmediatePropagation();
}, true);
savesDialog.addEventListener('close', () => { saveVersion++; });
