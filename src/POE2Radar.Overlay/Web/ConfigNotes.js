// Editor-only help. Never inject text into rule names or labels.
const cfgNotes=(()=>{
    const names = {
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
        summoningCircle:'召唤法阵、三角祭坛 / 召喚法陣、三角祭壇 / Summoning circle',
        checkpoint:'检查点、记录点 / 檢查點、記錄點 / Checkpoint',
        activeColor:'使用前颜色 / 使用前顏色 / Active color',
        usedColor:'使用后颜色 / 使用後顏色 / Used color',
        keepAfterUse:'使用后保留 / 使用後保留 / Keep after use',
        rules:'显示规则，先匹配的优先 / 顯示規則，先比對的優先 / First match wins',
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
            if(file==='markers' && key==='name'){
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
                    'shape 图标 / 圖示 · color 颜色 / 顏色 #RRGGBB · size 大小 0.5–40',
                    'opacity 不透明度 0–1 · label 文字（null 无文字 / 無文字）'].join('\n');
            }else if(file==='markers' && ['size','shape'].includes(key) && indent.length===4){
                note=key==='size'?'图标大小 / 圖示大小 / Icon size 0.5–40':'图标形状 / 圖示形狀 / Icon shape';
            }else if(file==='waystones' && key==='rules'){
                note='自定义评分 / 自訂評分 / Custom scoring rules';
            }else if(file!=='markers' || ['summoningCircle','checkpoint','activeColor','usedColor','keepAfterUse'].includes(key)){
                if(Object.hasOwn(fields,key)) note=fields[key];
            }
            if(!note)return line;
            return note.split('\n').map(x=>indent+'// '+x+'\n').join('')+line;
        });
    }
    return {show,strip};
})();
