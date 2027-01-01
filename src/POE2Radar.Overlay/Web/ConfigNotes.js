// Editor-only help. Never inject text into rule names or labels.
const cfgNotes=(()=>{
    const names = {
        'Ritual Used':'已用祭坛，按位置保留 / 已用祭壇 / Completed ritual',
        'Tormented Spirits':'精灵、雄鹿之灵 / 精靈、雄鹿之靈',
        'Hide Doryani Colossus Eye':'隐藏巨像眼睛 / 隱藏巨像眼睛',
        'Hide dead monsters':'隐藏死亡怪物 / 隱藏死亡怪物',
        'Hide opened chests':'隐藏已开宝箱 / 隱藏已開寶箱',
        'Hide completed encounters':'隐藏已完成玩法 / 隱藏已完成玩法',
        'Abyss Crack':'深渊裂缝、绿点 / 深淵裂縫、綠點',
        'Abyss Pit':'深渊中心坑、粉圈 / 深淵中心坑、粉圈',
        'Abyss Entrance':'深渊地下入口 / 深淵地下入口',
        'Abyss Lightless (Void)':'深渊无光怪物 / 深淵無光怪物',
        'Supplies Chest':'补给箱 / 補給箱',
        'Supplies Chest (estimate)':'补给箱估计位置 / 補給箱估計位置',
        WaygateDevice:'传送门装置 / 傳送門裝置',
        Waypoint:'传送点 / 傳送點', Checkpoint:'检查点、记录点 / 檢查點、記錄點',
        Entrance:'区域入口 / 區域入口', Stash:'仓库 / 倉庫',
        Portal:'传送门 / 傳送門', 'Town Portal':'回城门 / 回城門',
        'Quest Chest':'任务宝箱 / 任務寶箱', 'Quest Object':'任务物件 / 任務物件',
        'Quest Marker':'任务标记 / 任務標記', NPC:'非玩家角色',
        'Reforging Bench':'重铸台 / 重鑄台', 'Crafting Bench':'工艺台 / 工藝台',
        Shrine:'增益神坛、神殿 / 增益神壇、神殿',
        'Expedition Detonator':'探险炸坟引爆器 / 探險炸墳引爆器',
        'Hide Expedition Markers':'隐藏探险小点、引线 / 隱藏探險小點、引線',
        Expedition:'探险、远征、炸坟符文 / 探險、遠征、炸墳符文',
        Ritual:'祭祀、祭坛、五角星 / 祭祀、祭壇、五角星',
        Breach:'裂隙、不稳定裂隙 / 裂隙、不穩定裂痕',
        Strongbox:'保险箱、宝箱 / 保險箱、寶箱', Essence:'精髓',
        Player:'玩家', Transition:'区域通道 / 區域通道',
        'Point of Interest':'其他兴趣点 / 其他興趣點',
        'Delirium Mirror':'迷雾镜 / 迷霧鏡'
    };
    const tiers={Normal:'普通',Magic:'魔法',Rare:'稀有',Unique:'传奇 / 傳奇'};
    for(const [tier,zh] of Object.entries(tiers)){
        names['Monster · '+tier]=zh+' 怪物'+(tier==='Unique'?'、首领 / 首領 Boss':'');
        names['Chest · '+tier]=zh+' 宝箱 / 寶箱';
    }
    const fields={
        showFireEstimate:'传播火焰等效层数（实验）/ 傳播點燃估算 / Estimated FIRE · ≈ 为引爆前最后读到的层数，~ 为传播估算，? 为样本不足，独立于录制',
        fireRelative:'错过引爆时显示 R 相对强度 / 相對強度 / Relative FIRE index · 三组不同倍率吻合才显示，非实测层数',
        fireDecayIds:'腐朽层数属性 / 腐朽層數 / Decay stat IDs · 按顺序取首个存在的值，不相加',
        fireIgnitedIds:'点燃状态 / 點燃狀態 / Ignited flags · 任一为 1，还须核实点燃来源',
        fireConsumeMs:'层数归零确认窗口 / 層數歸零 / Consumption window 50–500 ms',
        fireLogChanges:'记录构筑变化 / 記錄構築變化 / Local fire profile log',
        fireHoldSeconds:'最后一次观测后保留秒数 / 顯示秒數 / FIRE display 1–30 s',
        intervalMs:'数据诊断 / 資料診斷 / Diagnostics · 小键盘 0 开始或结束，换图自动停止。保存后立即生效，录制中会写入新配置。\n主采样间隔 / 主採樣間隔 / Interval 25–2000 ms，实际受游戏帧率限制',
        detailMs:'技能、玩家、地面及常规状态间隔 / 詳細採樣 / Details 50–5000 ms',
        durationSeconds:'单次时长 / 單次秒數 / Duration 5–600 s',
        maxMiB:'文件上限 / 檔案上限 / File limit 1–128 MiB',
        radius:'采集半径（网格）/ 採集半徑 / Grid radius 1–500',
        monsterLimit:'每轮怪物 / 每輪怪物 / Monsters 0–100',
        groundLimit:'每轮地面和额外实体属性 / 每輪地面與物件 / Ground and extras 0–96',
        effectLimit:'每轮点燃、常规、地面各自状态预算 / 各組狀態上限 / Effect budget per group 0–64',
        terminalLimit:'每轮死亡快照 / 每輪死亡快照 / Terminal samples 0–100',
        playerStats:'自身属性和状态 / 自身屬性與狀態 / Player stats and effects',
        skillStats:'技能属性、使用计数和阶段 / 技能屬性 / Skill stats and use counters',
        areaStats:'区域属性和地图词缀 / 區域與地圖詞綴 / Area and map stats',
        deployedEntities:'部署实体关联 / 部署物件 / Deployed entities',
        captureVitals:'生命和护盾辅助对照 / 生命與能量護盾 / Vitals',
        captureEffects:'状态和来源 / 狀態與來源 / Effects and sources',
        fireGround:'燃油、燃烧地面 / 燃油與燃燒地面 / Oil and burning ground',
        statIds:'原始属性表编号 / 屬性編號 / Raw stat IDs · [] 全部，例 [3157,24508,24509,24510,27467]，不影响固定点燃摘要',
        skillNames:'技能名 / 技能名稱 / Skills · [] 全部，例 ["Oil","Chayula"]，以下均为不分大小写的部分匹配',
        effectNames:'状态名 / 狀態名稱 / Effects · [] 全部，例 ["ignited","decay","oil"]',
        monsterPaths:'怪物路径 / 怪物路徑 / Monsters · [] 全部，例 ["Boss"]',
        extraEntityPaths:'额外实体路径 / 額外物件路徑 / Extra entities · [] 不追加，例 ["Abyss","Ritual"]，与地面共用预算',
        mapEntry:'地图起点 / 地圖起點 / Map Entry · enabled 开关，radius 半径 1–40 像素，color 颜色，text 留空无字，最多 8 字',
        shrines:'神殿效果 / 神殿增益 / Shrines · fontSize 字号 8–36，text 两三个汉字，color 颜色，Unknown 未识别',
        circleReactivateRadius:'Legacy setting / \u65e7\u7248\u517c\u5bb9\u9879 (34+ ignored)',
        summoningCircle:'召唤法阵、三角祭坛 / 召喚法陣、三角祭壇 / Summoning circle',
        checkpoint:'检查点、记录点 / 檢查點、記錄點 / Checkpoint',
        activeColor:'使用前颜色 / 使用前顏色 / Active color',
        usedColor:'使用后颜色 / 使用後顏色 / Used color',
        keepAfterUse:'使用后保留 / 使用後保留 / Keep after use',
        rules:'显示规则，先匹配的优先 / 顯示規則，先比對的優先 / First match wins',
        bossRoomColor:'首领房间底色 / 首領房間 / Boss room · #RRGGBB',
        bossRoomOpacity:'房间外看时的不透明度 / 房外 / Outside 0–1',
        bossRoomHideAfterEntry:'进房后本图保持无色 / 進房後隱藏 / Hide after entry',
        bossRoomHideAfterKill:'确认首领死亡后本图保持无色 / 擊殺後隱藏 / Hide after kill',
        bossRoomInsideOpacity:'进入后不透明度 / 房內 / Inside · 0 关闭底色',
        bossRoomTiles:'首领房间地形关键词 / 首領房間 / Boss tile paths · 空数组关闭',
        interiorColor:'地形填充颜色 / 地形填充顏色 / Floor color',
        interiorOpacity:'地形不透明度 / Floor opacity 0–1',
        edgeColor:'轮廓颜色 / 輪廓顏色 / Outline color #RRGGBB',
        edgeOpacity:'轮廓不透明度 / 輪廓不透明度 / Outline opacity 0–1',
        outlinePreset:'轮廓模式 / 輪廓模式 / Outline mode\n0 自定 custom · 1 深色 dark · 2 亮黄 / 亮黃 yellow · 3 跑马灯 / 跑馬燈 rainbow',
        rainbowStepMs:'每色停留含渐变 / 每色停留含漸變 / Time per color 250–10000 ms',
        rainbowColors:'跑马灯调色盘 / 跑馬燈調色盤 / Rainbow palette 1–24',
        scaleMul:'地图缩放 / 地圖縮放 / Map scale 0.05–5',
        offX:'水平偏移 / Horizontal offset',offY:'垂直偏移 / Vertical offset',
        radarMapOpacity:'地图不透明度 / 地圖不透明度 / Map opacity 0–1',
        mapFontSize:'地图字号 / 地圖字號 / Label size 8–36',
        radarCurrentLayerOnly:'仅当前区域 / 僅目前區域 / Current layer only',
        showTerrain:'显示地形 / 顯示地形 / Show terrain',
        showDecay:'夏乌拉之捷腐蚀层数 / 夏烏拉之捷腐蝕層數 / Herald of Chayula Decay',
        bindings:'快捷键，使用虚拟键码 / 快捷鍵，使用虛擬鍵碼 / Virtual keys F1=112 … F12=123',
        radarToggleKey:'开关雷达 / 開關雷達 / Toggle radar',
        addNearestKey:'最近目标连线 / 最近目標連線 / Connect nearest',
        clearPathsKey:'清空连线 / 清空連線 / Clear paths',
        autoFlaskToggleKey:'自动喝药保留键 / 自動喝藥保留鍵 / Reserved flask toggle',
        quitKey:'退出雷达 / 退出雷達 / Exit radar',
        atlasInspectKey:'异界地图检查 / 異界地圖檢查 / Atlas inspect',
        dashboardKey:'打开设置 / 開啟設定 / Open dashboard',
        lifeKey:'生命药剂保留键 / 生命藥劑保留鍵 / Reserved life flask',
        manaKey:'魔力药剂保留键 / 魔力藥劑保留鍵 / Reserved mana flask',
        radarLayerKey:'当前区域与全图切换 / 目前區域與全圖切換 / Toggle layer',
        expedition:'探险爆破规划，填写键名 / 探險爆破規劃，填寫鍵名 / Expedition key name',
        yieldOnly:'只算收益 / 純收益 / Yield only',
        yieldRules:'收益权重与颜色 / 收益權重與顏色 / Yield weights and colors',
        batch:'批量评分 / 批次評分 / Batch scoring',
        enabled:'换界石检查 / 換界石檢查 / Waystone check',
        active:'当前方案编号，从 0 开始 / 目前方案編號，從 0 開始 / Active profile index',
        profiles:'换界石方案 / 換界石方案 / Waystone profiles',
        name:'方案名称 / 方案名稱 / Profile name', block:'避开词缀 / 避開詞綴 / Avoid',
        warn:'注意词缀 / 注意詞綴 / Caution',prefer:'偏好词缀 / 偏好詞綴 / Prefer'
    };
    function strip(text){
        return text.replace(/^[ \t]*\/\/[^\r\n]*(?:\r?\n|$)/gm,'');
    }
    function show(file,text){
        const source=strip(text);
        let raw=source;
        // Expand compact exports for line-by-line editing without parsing away unknown fields.
        if(!source.trim().includes('\n') && source.trim().startsWith('{')){
            try{raw=JSON.stringify(JSON.parse(source),null,2);}catch{return source;}
        }
        return raw.replace(/^([ \t]*)"(\w+)"[ \t]*:[^\r\n]*/gm,(line,indent,key)=>{
            let note='';
            if(file==='stone-score'||file==='tablets'){
                note=({enabled:'启用评分 / 啟用評分，false 关闭',name:'方案或阶段名称',unknownColor:'数据不完整 ? 的颜色',blockedColor:'命中禁用规则 ! 的颜色',
                    weights:'权重。stat:内部ID × 实际值，mod:内部ID × 1。负值扣分，0 取消继承。不要重复加同一收益。',
                    rules:'奖励规则。同 id 下层覆盖上层，enabled:false 取消。例 {"id":"效能","steps":[{"when":{"effect":{"min":40}},"points":10}]}',
                    steps:'同一 when 所有条件同时满足，min/max 含边界。points 可负，block:true 标 !',
                    personal:'true 为个人偏好，默认 false 计入收益',cumulative:'true 累计，否则只取最后一个匹配的阶梯',
                    stages:'按显性词缀数，取满足 minCount 的最大阶段。颜色分线为最低分，必须含 0。',
                    types:'按 Metadata 末段覆盖。Breach 裂隙、Abyss 深渊、Expedition 探险、Ritual 祭祀、Delirium 幻雾、Generic 辐照',
                    finalMinCount:'已腐化或状态未知的最低分级档。换界石默认 6，碑牌默认 4。不修改实际条数。',
                    corrupted:'确认腐化时最后覆盖。未知状态请核实游戏说明',overrides:'新增 Mod ID 定义。stats 按 Roll 顺序填写 id、min、max，详见本地雷达速查。'})[key]||'';
            }else if(file==='markers' && key==='name'){
                const value=line.slice(line.indexOf(':')+1).trim().replace(/,$/,'');
                let name;
                try{name=JSON.parse(value);}catch{return line;}
                note=Object.hasOwn(names,name)?names[name]+' / '+name:'自定义标记 / 自訂標記 / Custom marker';
            }else if(file==='markers' && key==='rules'){
                note=[fields.rules,
                    'enabled 启用 / 啟用 · hide 隐藏 / 隱藏 · navigable 可导航 / 可導航',
                    'categories 类别 / 類別 · match 路径关键词 / 路徑關鍵字 · mods 词缀 / 詞綴',
                    'rarity 稀有度 · reaction 阵营 / 陣營 · life 生死 · chest 宝箱状态 / 寶箱狀態',
                    'poi 兴趣点 / 興趣點 · encounter 玩法状态 / 玩法狀態',
                    'Object / Other · encounter = Complete 且指定 match 的可见规则按位置保留 / 同區記憶 / Remember completed pins',
                    'shape 图标 / 圖示 · color 颜色 / 顏色 #RRGGBB · size 大小 0.5–40',
                    'opacity 不透明度 0–1 · label 文字（null 无文字 / 無文字）'].join('\n');
            }else if(file==='markers' && ['size','shape'].includes(key) && indent.length===4){
                note=key==='size'?'图标大小 / 圖示大小 / Icon size 0.5–40':'图标形状 / 圖示形狀 / Icon shape';
            }else if(file==='waystones' && key==='rules'){
                note='自定义评分 / 自訂評分 / Custom scoring rules';
            }else if(file!=='markers' || ['mapEntry','shrines','circleReactivateRadius','summoningCircle','checkpoint','activeColor','usedColor','keepAfterUse'].includes(key)){
                if(Object.hasOwn(fields,key)) note=fields[key];
            }
            if(!note)return line;
            return note.split('\n').map(x=>indent+'// '+x+'\n').join('')+line;
        });
    }
    return {show,strip};
})();
