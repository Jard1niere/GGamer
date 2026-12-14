'use strict';

let toolsCache;
let jobsTimer;
let toolOperation = false;

function utilityCard(title, description) {
  const card = element('section', 'utility-card');
  const heading=element('h2');
  const glyphs={'游戏解压':'archive','转区启动':'globe','窗口缩放':'expand','游戏翻译':'translate','多连接下载':'download'};
  heading.append(icon(glyphs[title]),document.createTextNode(title));
  card.append(heading);
  if (description) card.append(element('p', 'field-note', description));
  return card;
}

function toolButton(label, operation, glyph) {
  return button(label, 'button secondary', event => runBusy(event.currentTarget, operation), glyph);
}

function renderTools() {
  const grid = element('div', 'utility-grid');
  const locale = utilityCard('转区启动', '使用日文区域运行 32 位游戏。');
  const games = element('select','field-input');
  games.setAttribute('aria-label','选择转区游戏');
  for (const game of state.Games.filter(g=>g.Exe && !g.SteamAppId)) {
    const choice = element('option','',game.Title);
    choice.value = game.Id;
    games.append(choice);
  }
  const runLocale = toolButton('日文转区启动', async () => {
    setState(await invoke('tools.locale',{gameId:games.value}));
    notify('游戏已转区启动');
  },'play');
  runLocale.disabled = !games.options.length;
  locale.append(games, runLocale);
  const scaling = utilityCard('窗口缩放', '启动 Magpie 后，用它的缩放快捷键放大游戏窗口。');
  scaling.append(toolButton('启动 Magpie', () => invoke('tools.start',{tool:'magpie'}), 'external'));
  const translator = utilityCard('游戏翻译', 'LunaTranslator 支持 HOOK、OCR 和翻译引擎配置。');
  translator.append(toolButton('启动 LunaTranslator', () => invoke('tools.start',{tool:'luna'}), 'external'));
  const archive = utilityCard('游戏解压', '支持 ZIP、RAR、7z 及其分卷。解压后确认导入。');
  const password = element('input','field-input');
  password.type='password';
  password.autocomplete='off';
  password.placeholder='压缩包密码（可选）';
  password.setAttribute('aria-label','压缩包密码');
  archive.append(password, toolButton('选择压缩包并解压', async () => {
    if (toolOperation) return;
    toolOperation = true;
    try {
      const result = await invoke('tools.extract',{password:password.value});
      if (!result) return;
      password.value='';
      draft=result.Draft;
      renderImport();
      importDialog.showModal();
      notify('已解压，确认后加入游戏库');
    } finally {toolOperation=false;}
  },'archive'));
  grid.append(archive,locale,scaling,translator);
  const downloader = utilityCard('多连接下载', 'HTTP / HTTPS 下载，服务器不支持分段时自动使用单连接。');
  const form = element('form','inline-form');
  const url = element('input','field-input');
  url.type='url';
  url.required=true;
  url.placeholder='https://…';
  url.setAttribute('aria-label','下载地址');
  const start = element('button','button primary','开始下载');
  form.append(url,start);
  form.addEventListener('submit',event=>{
    event.preventDefault();
    runBusy(start,async()=>{
      const id=await invoke('tools.download',{url:url.value.trim()});
      if(id) {url.value='';pollJobs();}
    });
  });
  const jobs=element('div','download-jobs');
  jobs.id='download-jobs';
  jobs.setAttribute('aria-live','polite');
  downloader.append(form,jobs);
  content.append(grid,downloader);
  pollJobs();
}

async function pollJobs() {
  clearTimeout(jobsTimer);
  let activeJobs = false;
  if(view!=='tools'||!native)return;
  try{
    const jobs=await invoke('tools.jobs');
    activeJobs=jobs.some(job=>job.Status==='下载中');
    const target=$('download-jobs');
    if(!target)return;
    target.replaceChildren();
    for(const job of jobs){
      const row=element('section','download-job');
      const title=element('div','download-job-title');
      title.append(element('strong','',job.Name),element('span','field-note',job.Status+' · '+job.Connections+' 连接'));
      const progress=element('progress','recent-progress');
      if(job.Total>0){progress.max=job.Total;progress.value=job.Received;}
      progress.setAttribute('aria-label',job.Name+' 下载进度');
      const summary=element('span','field-note',formatBytes(job.Received)+(job.Total>0?' / '+formatBytes(job.Total):''));
      row.append(title,progress,summary);
      if(job.Status==='下载中')row.append(toolButton('取消',async()=>{await invoke('tools.cancel',{jobId:job.Id});pollJobs();}));
      if(job.Error)row.append(element('p','field-note danger',job.Error));
      target.append(row);
    }
    icons(target);
  }catch(error){if($('download-jobs'))$('download-jobs').textContent=error.message;}
  finally{if(view==='tools'&&activeJobs)jobsTimer=setTimeout(pollJobs,1000);}
}

function formatBytes(value){
  if(value>=1024**3)return(value/1024**3).toFixed(2)+' GB';
  if(value>=1024**2)return(value/1024**2).toFixed(1)+' MB';
  return Math.round(value/1024)+' KB';
}

async function renderToolSettings(panel) {
  panel.append(element('p','settings-loading field-note','正在读取工具设置…'));
  try{
    toolsCache=await invoke('tools.settings');
    if(!panel.isConnected)return;
    populateToolSettings(panel,toolsCache);
  }catch(error){panel.replaceChildren(element('p','settings-loading field-note',error.message));}
}

function populateToolSettings(panel,data){
  const settings=data.Settings;
  panel.replaceChildren();
  let saving = Promise.resolve();
  function commit(field, value) {
    const operation = saving.then(async () => {
      const next = {...settings, [field]:value};
      toolsCache = await invoke('tools.save', {settings:next});
      Object.assign(settings, toolsCache.Settings);
    });
    saving = operation.catch(() => {});
    return operation;
  }
  function row(title,description,control){
    const item=element('div','setting-row');
    const copy=element('div','settings-copy');
    copy.append(element('h2','',title));
    if(description)copy.append(element('p','field-note',description));
    item.append(copy,control);
    panel.append(item);
  }
  function toggle(field,label){
    const input=element('input','setting-check');
    input.type='checkbox';input.checked=settings[field];
    input.setAttribute('aria-label',label);
    input.addEventListener('change',async()=>{
      const old=settings[field];
      let applied = false;
      await runBusy(input,async()=>{await commit(field,input.checked);applied=true;});
      if(!applied)input.checked=old;
    });
    return input;
  }
  row('日文转区启动','对 32 位游戏启用 Locale Emulator。',toggle('LocaleEnabled','默认日文转区启动'));
  row('随游戏启动 Magpie','缩放快捷键由 Magpie 响应。',toggle('MagpieAuto','随游戏启动 Magpie'));
  const mode=element('select','field-input utility-select');
  mode.setAttribute('aria-label','默认缩放模式');
  const normal=element('option','','沿用当前设置');normal.value='-1';mode.append(normal);
  for(const item of data.Modes){const option=element('option','',item.Name);option.value=item.Id;mode.append(option);}
  mode.value=String(settings.MagpieMode);
  mode.addEventListener('change',()=>runBusy(mode,async()=>{
    try { await commit('MagpieMode',Number(mode.value)); }
    catch(error) { mode.value=String(settings.MagpieMode); throw error; }
    notify('下次启动 Magpie 时应用');
  }));
  row('默认缩放模式','Magpie 正在运行时可在它的窗口中调整。',mode);
  row('随游戏启动翻译器','HOOK、OCR、接口与密钥在翻译器内配置。',toggle('LunaAuto','随游戏启动翻译器'));
  row('翻译引擎参数','打开 LunaTranslator 调整翻译设置。',toolButton('打开翻译器',()=>invoke('tools.start',{tool:'luna'})));
  const connections=element('select','field-input utility-select');
  connections.setAttribute('aria-label','下载连接数');
  for(const number of [1,2,4,8,16]){const option=element('option','',number+' 连接');option.value=number;connections.append(option);}
  connections.value=settings.Connections;
  connections.addEventListener('change',()=>runBusy(connections,async()=>{
    try { await commit('Connections',Number(connections.value)); }
    catch(error) {connections.value=settings.Connections;throw error;}
  }));
  row('下载连接数','对之后创建的下载任务生效。',connections);
  for(const [purpose,title,field] of [['download','下载目录','DownloadDirectory'],['extract','解压目录','ExtractDirectory']]){
    row(title,settings[field]||'使用时选择',toolButton('选择目录',async()=>{
      const next=await invoke('tools.folder',{purpose});
      if(next&&panel.isConnected){toolsCache=next;populateToolSettings(panel,next);}
    },'folder'));
  }
  row('工具许可与源码','内置组件及其来源说明。',toolButton('打开目录',()=>invoke('tools.licenses'),'folder'));
  icons(panel);
}
