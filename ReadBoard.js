(() => {
  // Read the selected public build in the planner's WebView.
  if (location.origin !== 'https://www.d2core.com' || location.pathname !== '/d4/planner')
    return {error:'页面地址发生变化'};
  const q = new URLSearchParams(location.search);
  const app = document.querySelector('#app')?.__vue_app__;
  const data = app?.config.globalProperties.$store?.state.ssr?.data;
  if (!data) return {wait:'等待暗黑核初始化'};
  const bd = data['d4_build_' + q.get('bd')]?.data;
  if (!bd?.variants) return {wait:'未获得公开构筑，请检查链接和网络'};
  const selected = Number(q.get('var') || 1)-1;
  if (!bd.variants[selected]) return {error:'该变体不存在，请核对 var 编号'};
  const db = Object.keys(data).filter(k=>k.includes('paragon')).map(k=>data[k])
    .find(d=>d?.[bd.char]?.board);
  if (!db && bd.variants.some(v=>Object.keys(v.paragon || {}).length))
    return {wait:'等待巅峰盘数据库'};
  const cls = db?.[bd.char];
  // Reuse the planner's own formatter for quality, weapon and skill scaling.
  // Export names change on deployments. Identify it by its affix fields.
  const state = window.__d4GuideGear ||= {start:performance.now()};
  if (!state.started && bd.variants.some(v=>v.gear)) {
    state.started = true;
    const src = document.querySelector('script[type=module][src*="/assets/index-"]')?.src;
    if (src && new URL(src).origin===location.origin) {
      import(src).then(module=>{
        state.format = Object.values(module).find(f=>{
          if (typeof f!=='function') return false;
          const body = Function.prototype.toString.call(f);
          return ['critLevel','c_lightgray','descTpl','tempered','greater'].every(s=>body.includes(s));
        });
      }).catch(()=>{});
    }
  }
  const socketTypes=new Set(bd.variants.flatMap(v=>Object.values(v.gear||{})
    .flatMap(x=>Object.values(x?.sockets||{}).map(s=>s?.type))));
  const waitingSockets=['gem','rune'].some(t=>socketTypes.has(t) && !data['zhCN_'+t]?.length);
  if (state.started && (waitingSockets || !state.format || !data.zhCN_affix?.length || !data.attributeFormulas)
      && performance.now()-state.start<4000) return {wait:'等待装备词条'};
  function names(list) {
    return new Map((Array.isArray(list)?list:[]).map(d=>[d.key,d.name]));
  }
  const gems=names(data.zhCN_gem), runes=names(data.zhCN_rune);
  function sockets(item) {
    const entries=Object.values(item.sockets||{}).filter(s=>s?.key);
    const labels=entries.map(s=>{
      const rune=s.type==='rune'||runes.has(s.key);
      const name=(rune?runes:gems).get(s.key)||s.name||s.key;
      return {type:rune?'符文':'宝石',name};
    });
    if (!labels.length) return '';
    if (labels.every(s=>s.type===labels[0].type)) {
      const first=labels[0];
      if (labels.length>1 && first.type==='宝石' && labels.every(s=>s.name===first.name))
        return '宝石  '+first.name+' × '+labels.length;
      return first.type+'  '+labels.map(s=>s.name).join(first.type==='符文'?' + ':'、');
    }
    return labels.map(s=>s.type+' '+s.name).join('  ·  ');
  }
  const types = {Helm:'头盔',ChestArmor:'胸甲',Gloves:'手套',Legs:'裤子',Boots:'靴子',
    Amulet:'护符',Ring:'戒指',Sword:'单手剑',Mace:'单手锤',Axe:'单手斧',Sword2H:'双手剑',
    Mace2H:'双手锤',Axe2H:'双手斧',Polearm:'长柄武器',Dagger:'匕首',Bow:'弓',Crossbow:'弩',
    Staff:'法杖',Wand:'魔杖',Focus:'法器',Shield:'盾牌',Totem:'图腾',Scythe:'镰刀',
    Scythe2H:'双手镰刀',Glaive:'长柄刀',Quarterstaff:'长棍'};
  if (Array.isArray(data.zhCN_uniqueItem)) for (const d of data.zhCN_uniqueItem)
    if (d?.equipTypeName && !types[d.equipType]) types[d.equipType]=d.equipTypeName;
  function equipment(v) {
    const counts = {};
    return Object.values(v.gear || {}).filter(x=>x && !x.deleted && (x.itemType || x.mods)).map(x=>{
      const type = types[x.itemType] || x.itemType || '装备';
      counts[type]=(counts[type]||0)+1;
      const kind = type+(counts[type]>1?' '+counts[type]:'');
      const mods = Array.isArray(x.mods)?x.mods.filter(m=>m?.name):[];
      let rows=[];
      try {
        const result=state.format(mods,x.itemType,x.itemPower,x.quality,false,data.zhCN_affix);
        if (Array.isArray(result)) rows=result;
      } catch {} // A site change must not prevent paragon import.
      const affixes=mods.map(m=>{
        const index=rows.findIndex(r=>r?.key===m.name);
        const row=index<0?null:rows.splice(index,1)[0];
        const text=String(row?.desc||'').replace(/\{c_lightgray\}.*?\{\/c\}/g,'')
          .replace(/\{\/?c[^}]*\}/g,'').trim();
        return {text:text||'词条暂无法解析',master:m.critLevel>0,
          greater:!!(row?.greater??m.greater),tempered:!!row?.tempered};
      });
      return {kind,name:x.name||'',affixes,sockets:sockets(x)};
    });
  }
  function readVariant(v, i) {
  const boards = [];
  for (const [key,b] of Object.entries(v.paragon || {})) {
    if (!b || b.deleted) continue;
    const def = cls.board[key];
    if (!def) return {title:v.name,gear:equipment(v),error:'找不到对应赛季的盘面数据'};
    const nodes = [], spent = new Set(b.data || []);
    def.data.forEach((line,row)=>line.split(',').forEach((id,col)=>{
      if (!id) return;
      const nd = cls.node[id] || db.Generic?.node?.[id];
      if (!nd) return;
      const active = spent.has([row,col,id].join('_')) || !!nd.start;
      let x=col,y=row;
      for (let i=0;i<b.rotate;i++) [x,y]=[20-y,x];
      const type = /Gate/.test(id)?'gate':/Socket|Glyph/.test(id)?'socket':
        nd.start?'start':String(nd.rarity || nd.type || '').toLowerCase();
      nodes.push({x,y,active,type});
    }));
    const glyphKey = Object.values(b.glyph || {}).find(Boolean);
    const glyph = cls.glyph?.[glyphKey]?.name || db.Generic?.glyph?.[glyphKey]?.name || '';
    boards.push({name:def.name,x:b.x,y:b.y,order:b.index||0,turn:b.rotate||0,glyph,nodes});
  }
  boards.sort((a,b)=>a.order-b.order);
  return {title:v.name || v.title || ('方案 '+(i+1)),boards,gear:equipment(v)};
  }
  return {selected,buildTitle:String(bd.title||'').trim(),variants:bd.variants.map(readVariant)};
})()
