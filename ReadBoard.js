(() => {
  // Only read the selected public build and its paragon definitions.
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
  if (!db) return {wait:'等待巅峰盘数据库'};
  const cls = db[bd.char];
  function readVariant(v, i) {
  const boards = [];
  for (const [key,b] of Object.entries(v.paragon || {})) {
    if (!b || b.deleted) continue;
    const def = cls.board[key];
    if (!def) return {error:'找不到对应赛季的盘面数据'};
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
  return {title:v.name || v.title || ('方案 '+(i+1)),boards};
  }
  return {selected,variants:bd.variants.map(readVariant)};
})()
