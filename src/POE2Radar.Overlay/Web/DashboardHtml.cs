namespace POE2Radar.Overlay.Web;

/// <summary>
/// Self-contained web dashboard served at <c>GET /</c> by <see cref="ApiServer"/>. One inlined
/// HTML/CSS/JS document — no external assets beyond Google Fonts. The Console tab reads/writes
/// radar/visual settings via <c>/api/settings</c> (the only writes it makes — flags + calibration,
/// never flask/automation); the Filters tab manages watched/hidden lists via <c>/api/watched</c> /
/// <c>/api/hidden</c>; the Dashboard tab polls the same-origin read endpoints (<c>/state</c>,
/// <c>/entities</c>, <c>/landmarks</c>, <c>/api/nav</c>).
/// </summary>
internal static class DashboardHtml
{
    public static readonly string Page = """
<!DOCTYPE html>
<html lang="zh-Hant-TW">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>POE2Radar — 控制台</title>
<!-- Self-contained: no external fonts/CDNs. Falls back to local system serif/mono fonts. -->
<style>
  :root{
    --bg:#0a0907; --bg2:#100d09; --panel:#15110b; --panel2:#1b1610;
    --line:#3a2f1d; --line-soft:#271f14;
    --ink:#e8dcc2; --ink-dim:#9c8e72; --ink-faint:#6b5f49;
    --gold:#c8a049; --gold-bright:#ecca7e; --gold-deep:#8a6d34;
    --blood:#9c342a; --blood-bright:#d6584a;
    --rare:#f1e36b; --magic:#7f93ff; --unique:#d2641e; --normal:#cdc6b4;
    --good:#79b06a; --poi:#4bb3c4;
    --shadow:0 18px 40px -20px rgba(0,0,0,.9);
  }
  *{box-sizing:border-box}
  html,body{height:100%}
  body{
    margin:0; background:
      radial-gradient(120% 90% at 50% -10%, #1a150d 0%, var(--bg) 55%) fixed,
      var(--bg);
    color:var(--ink);
    font-family:"IBM Plex Mono","Consolas",ui-monospace,monospace;
    font-size:13px; line-height:1.5;
    -webkit-font-smoothing:antialiased;
    overflow:hidden;
  }
  /* grain + vignette atmosphere */
  body::before{
    content:""; position:fixed; inset:0; pointer-events:none; z-index:999;
    background:radial-gradient(120% 120% at 50% 40%, transparent 58%, rgba(0,0,0,.55) 100%);
    mix-blend-mode:multiply;
  }
  body::after{
    content:""; position:fixed; inset:0; pointer-events:none; z-index:998; opacity:.045;
    background-image:url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='160' height='160'%3E%3Cfilter id='n'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='.9' numOctaves='2'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23n)'/%3E%3C/svg%3E");
  }

  .shell{display:grid; grid-template-rows:auto 1fr; height:100vh}

  /* ── masthead ── */
  header{
    display:flex; align-items:center; gap:20px; padding:14px 26px;
    border-bottom:1px solid var(--line);
    background:linear-gradient(180deg, rgba(30,24,14,.6), transparent);
  }
  .mark{display:flex; align-items:baseline; gap:12px}
  .mark h1{
    font-family:"Cinzel","Georgia",serif; font-weight:700; font-size:22px; margin:0;
    letter-spacing:.14em; color:var(--gold-bright);
    text-shadow:0 1px 0 #000, 0 0 22px rgba(200,160,73,.25);
  }
  .mark .sub{font-size:10px; letter-spacing:.42em; color:var(--ink-faint); text-transform:uppercase}
  .hgap{flex:1}
  .conn{display:flex; align-items:center; gap:9px; font-size:11px; letter-spacing:.1em; color:var(--ink-dim); text-transform:uppercase}
  .dot{width:9px; height:9px; border-radius:50%; background:var(--blood); box-shadow:0 0 0 0 rgba(214,88,74,.5); }
  .conn.live .dot{background:var(--good); animation:pulse 2.2s infinite}
  @keyframes pulse{0%{box-shadow:0 0 0 0 rgba(121,176,106,.5)}70%{box-shadow:0 0 0 7px rgba(121,176,106,0)}100%{box-shadow:0 0 0 0 rgba(121,176,106,0)}}
  .area-chip{
    font-family:"Cinzel","Georgia",serif; letter-spacing:.08em; color:var(--ink);
    border:1px solid var(--line); padding:5px 14px; border-radius:2px;
    background:var(--panel); font-size:13px;
  }
  .area-chip b{color:var(--gold-bright); font-weight:600}

  /* ── body grid ── */
  .body{display:grid; grid-template-columns:300px 1fr; gap:0; min-height:0}
  aside{
    border-right:1px solid var(--line); padding:22px 22px 0;
    overflow-y:auto; background:linear-gradient(180deg, rgba(20,16,10,.5), transparent 220px);
  }
  main{display:grid; grid-template-rows:auto 1fr; min-height:0; min-width:0}

  /* ── vitals ── */
  .vital{margin-bottom:18px}
  .vital .vlabel{display:flex; justify-content:space-between; font-size:10px; letter-spacing:.18em; text-transform:uppercase; color:var(--ink-dim); margin-bottom:6px}
  .vital .vlabel .num{color:var(--ink); font-weight:600}
  .bar{height:9px; border:1px solid var(--line); background:#0c0a07; border-radius:1px; overflow:hidden; position:relative}
  .bar > i{display:block; height:100%; transition:width .35s ease}
  .bar.hp > i{background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}
  .bar.es > i{background:linear-gradient(90deg,#1f6e63,#33e0c4)}
  .bar.mana > i{background:linear-gradient(90deg,#23306e,var(--magic))}

  .sect{font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.22em; text-transform:uppercase; color:var(--gold); margin:24px 0 12px; display:flex; align-items:center; gap:10px}
  .sect::after{content:""; flex:1; height:1px; background:linear-gradient(90deg,var(--line),transparent)}

  .kv{display:flex; justify-content:space-between; padding:5px 0; border-bottom:1px dotted var(--line-soft); font-size:12px}
  .kv span:first-child{color:var(--ink-faint); letter-spacing:.04em}
  .kv span:last-child{color:var(--ink); font-weight:500}

  .tally{display:grid; grid-template-columns:1fr 1fr; gap:7px; margin-top:4px}
  .tally .t{border:1px solid var(--line-soft); background:var(--panel); padding:9px 10px; border-radius:2px}
  .tally .t .n{font-size:20px; font-weight:600; color:var(--gold-bright); font-family:"Cinzel","Georgia",serif; line-height:1}
  .tally .t .l{font-size:9px; letter-spacing:.16em; text-transform:uppercase; color:var(--ink-faint); margin-top:4px}

  /* ── zone leveling notes ── */
  .znotes{margin-top:12px; padding:11px 13px; border:1px solid var(--line-soft); border-left:2px solid var(--gold-deep); border-radius:2px; background:var(--panel); white-space:pre-wrap; font-size:11px; line-height:1.5; color:var(--ink-dim); max-height:240px; overflow:auto}
  .znotes .zt{font-family:"Cinzel","Georgia",serif; font-size:11px; letter-spacing:.1em; color:var(--gold-bright); margin-bottom:6px; white-space:normal}

  /* ── tabs ── */
  #ws .ws-top,#ws .ws-actions{display:flex;gap:10px;align-items:center;flex-wrap:wrap}
  #ws .ws-top{margin-bottom:18px}
  #livecfg .workspace{display:grid;grid-template-columns:minmax(0,1fr) minmax(310px,46%);gap:20px;align-items:start}
  #livecfg .workspace>*{min-width:0}
  #livecfg .workspace label{display:flex;align-items:center;gap:4px;cursor:pointer}
  #cfgCanvas{display:block;aspect-ratio:1;width:100%;height:auto;border-radius:8px;margin:10px 0;background:radial-gradient(ellipse at 70% 30%,#39414b,#12181e 60%,#080b0d)}
  #cfgCanvas.day{background:radial-gradient(ellipse at 30% 60%,#fff4ce,#d3bc94 55%,#9c9086)}
  #cfgNote{color:var(--ink-dim);overflow-wrap:anywhere}
  #cfgBadges{display:flex;align-items:center;gap:6px;margin:8px 0;flex-wrap:wrap}
  @media(max-width:950px){#livecfg .workspace{grid-template-columns:minmax(0,1fr)}#cfgCanvas{max-width:520px}}
  #livecfg .tools{display:flex;align-items:center;gap:9px;flex-wrap:wrap}
  #livecfg :is(button,select,textarea){background:#121519;color:var(--ink);border:1px solid var(--line);padding:9px 12px;border-radius:5px}
  #livecfg :is(button,select){cursor:pointer}
  #livecfg button:not(:disabled):hover,#livecfg :focus-visible{outline:1px solid var(--gold-bright)}
  #livecfg #cfgSave{background:var(--gold-bright);color:#201808;font-weight:bold}
  #livecfg :disabled{opacity:.55;cursor:default}
  #livecfg textarea{display:block;width:100%;min-height:300px;height:50vh;resize:vertical;font:14px/1.55 Consolas,monospace;tab-size:2;margin:12px 0;white-space:pre;overflow:auto}
  #livecfg p{line-height:1.6;color:var(--ink-dim)}
  #cfgState{color:var(--gold-bright);overflow-wrap:anywhere}
  #cfgState.bad{color:#ff9483}
  #ws .ws-actions{margin:12px 0}
  #ws #wsRules{min-height:21em;font:14px/1.55 Consolas,monospace}
  #ws .ws-chip,#cfgBadges .ws-chip{display:inline-block;padding:3px 10px;border-radius:5px;font-weight:700}
  #ws #wsBands{display:flex;gap:8px;flex-wrap:wrap;margin:8px 0}
  #ws #wsError{color:#ff998a}
  #ws button,#ws input:not([type=checkbox]),#ws select,#ws textarea{font:inherit;font-size:14px;border:1px solid var(--line);border-radius:4px;padding:9px 12px;background:#100e0b;color:var(--ink)}
  #ws button{cursor:pointer;color:var(--gold-bright)}
  #ws #wsSave{background:var(--gold-bright);color:#221705;font-weight:bold}
  #ws button:disabled{opacity:.45;cursor:default}
  #ws :focus-visible{outline:2px solid var(--gold)}
  #ws .ws-cols{display:grid;grid-template-columns:repeat(auto-fit,minmax(230px,1fr));gap:14px;margin:16px 0}
  #ws textarea{width:100%;min-height:132px;line-height:1.7;resize:vertical;margin-top:6px}
  #ws p{color:var(--ink-dim);font-size:13px;line-height:1.7;margin:8px 0}
  #ws .ws-output{display:flex;gap:8px;align-items:center;margin-top:12px;flex-wrap:wrap}
  #ws .ws-output input{flex:1;min-width:160px;font-family:monospace}
  #ws #wsMsg{color:var(--gold-bright)}
  #ws label{font-size:14px}
  .tabs{display:flex;flex-wrap:wrap; gap:2px; padding:14px 26px 0; border-bottom:1px solid var(--line)}
  .tab{
    font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.16em; text-transform:uppercase;
    color:var(--ink-faint); background:transparent; border:1px solid transparent; border-bottom:none;
    padding:9px 20px; cursor:pointer; border-radius:3px 3px 0 0; position:relative; top:1px;
  }
  .tab:hover{color:var(--ink-dim)}
  .tab.on{color:var(--gold-bright); background:var(--panel); border-color:var(--line); }
  .tab.on::after{content:""; position:absolute; left:0; right:0; bottom:-1px; height:2px; background:var(--panel)}

  .view{overflow:auto; padding:22px 26px; min-height:0}
  .view[hidden]{display:none}
  /* ── atlas tab ── */
  .arow{display:grid; grid-template-columns:minmax(200px,2fr) minmax(120px,1.4fr) 120px; gap:10px; align-items:center;
        padding:5px 10px; border-bottom:1px solid var(--line); font-size:13px}
  .arow.ahead{font-weight:600; color:var(--ink-dim); border-bottom:1px solid var(--line); position:sticky; top:0; background:var(--panel)}
  .arow.val{background:rgba(255,168,38,.07)}
  .arow .acode{font-family:ui-monospace,Consolas,monospace; color:var(--ink)}
  .arow.val .acode{color:var(--gold-bright)}
  .arow .aname{color:var(--ink-dim)}
  .arow .aid{display:inline-block; min-width:22px; color:var(--ink-dim); font-family:ui-monospace,Consolas,monospace}
  .rin{color:#6ee787; font-weight:600} .rno{color:var(--ink-dim); opacity:.5}
  .arow.nrow{grid-template-columns:60px minmax(90px,1fr) minmax(200px,2fr) 130px; cursor:pointer}
  .arow.nrow:hover{background:rgba(255,255,255,.04)}
  .arow.nrow.sel{background:rgba(60,220,255,.16); outline:1px solid var(--edge,#3cdcff)}
  .amono{font-family:ui-monospace,Consolas,monospace; color:var(--ink-dim); font-size:12px}
  .ntag{font-size:10px; font-weight:600; padding:0 6px; border-radius:8px; border:1px solid var(--line); margin-right:3px}
  .ntag.tc{color:#ff9f43;border-color:#a35a00} .ntag.tv{color:var(--ink-dim)} .ntag.tu{color:#6ee787;border-color:#2f6b3f}
  .ntag.tk{color:#73a6ff;border-color:#2a4a80} .ntag.ts{color:#c98bff;border-color:#5a3a80}
  .akind{font-size:11px; font-weight:600; padding:1px 8px; border-radius:10px; border:1px solid var(--line); color:var(--ink-dim)}
  .akind.k-boss{color:#ff7300; border-color:#ff7300} .akind.k-unique{color:#ff9f43; border-color:#a35a00}
  .akind.k-tower{color:#73a6ff; border-color:#2a4a80} .akind.k-merchant{color:#c98bff; border-color:#5a3a80}

  /* ── controls ── */
  .controls{display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin-bottom:16px}
  .chip{
    font-size:11px; letter-spacing:.06em; color:var(--ink-dim);
    border:1px solid var(--line-soft); background:var(--panel); padding:6px 12px; border-radius:14px; cursor:pointer;
    transition:all .15s;
  }
  .chip:hover{border-color:var(--gold-deep); color:var(--ink)}
  .chip.on{background:var(--gold-deep); border-color:var(--gold); color:#1a140a; font-weight:600}
  .chips{display:flex; flex-wrap:wrap; gap:6px; margin:4px 0 12px}
  input[type=search]{
    font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07;
    border:1px solid var(--line); border-radius:2px; padding:7px 12px; min-width:200px; flex:1;
  }
  input[type=search]:focus{outline:none; border-color:var(--gold-deep)}
  input[type=search]::placeholder{color:var(--ink-faint)}

  /* ── tables ── */
  table{width:100%; border-collapse:collapse; font-size:12px}
  thead th{
    text-align:left; font-weight:500; font-size:10px; letter-spacing:.14em; text-transform:uppercase;
    color:var(--ink-faint); padding:8px 10px; border-bottom:1px solid var(--line); position:sticky; top:-22px;
    background:var(--bg);
  }
  tbody td{padding:7px 10px; border-bottom:1px solid var(--line-soft); white-space:nowrap}
  tbody tr:hover{background:rgba(200,160,73,.05)}
  .meta{color:var(--ink-faint); font-size:11px; max-width:380px; overflow:hidden; text-overflow:ellipsis}
  .rar-Normal{color:var(--normal)} .rar-Magic{color:var(--magic)} .rar-Rare{color:var(--rare)} .rar-Unique{color:var(--unique)}
  .pill{font-size:9px; letter-spacing:.1em; text-transform:uppercase; padding:2px 7px; border-radius:10px; border:1px solid currentColor}
  .friendly{color:var(--good)} .hostile{color:var(--blood-bright)}
  .num-r{text-align:right; color:var(--ink-dim)}
  .hpbar{width:60px; height:6px; border:1px solid var(--line); border-radius:1px; overflow:hidden; display:inline-block; vertical-align:middle}
  .hpbar > i{display:block; height:100%; background:linear-gradient(90deg,#6e1f18,var(--blood-bright))}

  .lm{display:flex; align-items:center; gap:14px; padding:11px 14px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:8px; background:var(--panel)}
  .lm:hover{border-color:var(--gold-deep)}
  .lm .name{font-family:"Spectral","Georgia",serif; font-size:15px; color:var(--gold-bright); font-style:italic}
  .lm .path{font-size:10px; color:var(--ink-faint); overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .lm .dist{margin-left:auto; font-family:"Cinzel","Georgia",serif; color:var(--ink); font-size:14px; flex:none}
  .lm .dist small{color:var(--ink-faint); font-size:9px; letter-spacing:.1em; display:block; text-align:right}

  .empty{color:var(--ink-faint); text-align:center; padding:60px 0; font-style:italic; font-family:"Spectral","Georgia",serif; font-size:15px}
  ::-webkit-scrollbar{width:10px;height:10px}
  ::-webkit-scrollbar-thumb{background:var(--line); border-radius:5px; border:2px solid var(--bg)}
  ::-webkit-scrollbar-track{background:transparent}

  /* ── console / control panel ── */
  .panel-grid{display:grid; grid-template-columns:repeat(auto-fill,minmax(330px,1fr)); gap:22px; align-items:start}
  .card{border:1px solid var(--line); border-radius:4px; background:var(--panel); padding:18px 22px; box-shadow:var(--shadow)}
  .card h3{font-family:"Cinzel","Georgia",serif; font-size:12px; letter-spacing:.2em; text-transform:uppercase; color:var(--gold); margin:0 0 8px}
  .card h3 .tag{color:var(--ink-faint); font-size:10px; letter-spacing:.1em}
  .row{display:flex; align-items:center; justify-content:space-between; gap:16px; padding:11px 0; border-bottom:1px dotted var(--line-soft)}
  .row:last-child{border-bottom:none}
  .row .rl{font-size:12px; color:var(--ink); min-width:0}
  .row .rl small{display:block; color:var(--ink-faint); font-size:10px; letter-spacing:.03em; margin-top:3px; line-height:1.4}
  .sw{position:relative; width:44px; height:23px; flex:none; cursor:pointer; display:inline-block}
  .sw input{opacity:0; width:0; height:0; position:absolute}
  .sw .track{position:absolute; inset:0; background:#0c0a07; border:1px solid var(--line); border-radius:12px; transition:.2s}
  .sw .knob{position:absolute; top:3px; left:3px; width:15px; height:15px; border-radius:50%; background:var(--ink-faint); transition:.2s}
  .sw input:checked ~ .track{background:var(--gold-deep); border-color:var(--gold)}
  .sw input:checked ~ .knob{transform:translateX(21px); background:var(--gold-bright); box-shadow:0 0 9px -1px var(--gold-bright)}
  .numin{font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:6px 9px; width:96px; text-align:right}
  .numin:focus{outline:none; border-color:var(--gold-deep)}
  .ro{color:var(--gold-bright); font-family:"Cinzel","Georgia",serif; font-size:14px}
  .rb-head,.rb-tools,.rb-controls,.rb-colors{display:flex;align-items:center;flex-wrap:wrap;gap:8px}
  .rb-head{justify-content:space-between;margin-bottom:12px}
  .rb-head h3{margin:0}
  .rb-colors{gap:7px;margin:3px 0 15px}
  .rb-colors button{background:var(--swatch);width:30px;height:30px;border:1px solid #ffffff40;border-radius:50%;cursor:pointer;position:relative}
  .rb-colors button[aria-pressed="true"]{outline:2px solid var(--gold-bright);outline-offset:2px}
  .rb-colors button[aria-pressed="true"]:after{content:"";position:absolute;inset:10px;border:2px solid white;border-radius:50%;box-shadow:0 0 0 1px #16120c}
  .rb-controls{gap:20px;margin:6px 0 16px}
  #rbWheel{width:156px;height:156px;position:relative;border-radius:50%;touch-action:none;cursor:crosshair;
    background:radial-gradient(circle closest-side,white,transparent),conic-gradient(red,yellow,lime,cyan,blue,magenta,red)}
  #rbWheel:before{content:"";position:absolute;inset:0;border-radius:50%;background:black;opacity:var(--shade,0)}
  #rbPointer{position:absolute;width:14px;height:14px;transform:translate(-50%,-50%);border:2px solid white;border-radius:50%;box-shadow:0 0 0 1px black,0 1px 5px #000a;pointer-events:none}
  .rb-fields{flex:1;min-width:132px;display:grid;gap:10px;font-size:12px;color:var(--ink)}
  .rb-fields label{display:flex;align-items:center;justify-content:space-between;gap:6px}
  .rb-fields input[type=range]{width:100%;margin:0;accent-color:var(--gold-bright)}
  #rbHex{width:90px;font-family:monospace}
  #rbSample{background:linear-gradient(105deg,#15202e 50%,#d8c9a4 50%);border-radius:3px;height:32px;display:grid;align-items:center}
  #rbSample:after{content:"";height:3px;margin:0 8px;background:var(--sample)}
  .rb-tools button{border:1px solid var(--line);background:#18150e;color:var(--gold-bright);font:inherit;font-size:12px;padding:6px 9px;border-radius:3px;cursor:pointer}
  .rb-tools button:disabled{opacity:.4;cursor:default}
  .rb-tools button:hover:enabled{border-color:var(--gold)}
  #rbReset{margin-left:auto;color:var(--ink-faint)}
  #rbFailure{color:var(--blood-bright);font-size:12px}
  .hint-row{color:var(--ink-faint)!important; font-size:11px!important; font-style:italic}
  .saved{font-size:10px; letter-spacing:.18em; text-transform:uppercase; color:var(--good); opacity:0; transition:opacity .3s}
  .saved.show{opacity:1}

  /* ── icon / mechanic style editors ── */
  .stylerow{display:flex; align-items:center; gap:9px; padding:9px 0; border-bottom:1px dotted var(--line-soft); flex-wrap:wrap}
  .stylerow:last-child{border-bottom:none}
  .stylerow .nm{flex:1 1 110px; min-width:90px; font-size:12px; color:var(--ink)}
  .stylerow .sw{width:38px; height:20px}
  .stylerow .sw .knob{width:13px; height:13px}
  .stylerow .sw input:checked ~ .knob{transform:translateX(18px)}
  input[type=color]{width:30px; height:24px; padding:0; border:1px solid var(--line); background:#0c0a07; border-radius:2px; cursor:pointer; flex:none}
  input[type=range].op{width:78px; accent-color:var(--gold); flex:none}
  .opv{font-size:10px; color:var(--ink-faint); width:30px; text-align:right}
  .numin.sz{width:56px}
  .mechrow{border:1px solid var(--line-soft); border-radius:3px; background:var(--panel2); padding:10px 12px; margin-bottom:8px}
  .mechrow .top{display:flex; align-items:center; gap:9px; margin-bottom:8px}
  .modgroups{display:flex; flex-wrap:wrap; align-items:center; gap:5px; margin:6px 0}
  .modgroup{display:inline-flex; flex-wrap:wrap; align-items:center; gap:4px; border:1px solid var(--line); border-radius:4px; padding:4px; cursor:pointer}
  .modgroup.active{border-color:var(--gold); background:var(--panel)}
  .modterm{display:inline-flex; gap:4px; align-items:center; padding:2px 5px; border-radius:4px; background:rgba(200,160,73,.14)}
  .modterm button{border:0; background:none; color:var(--ink-dim); cursor:pointer; padding:0 2px}
  .modedit{display:flex; gap:5px; align-items:center; margin-bottom:8px}
  .modedit input{flex:1; min-width:0; margin:0}
  .mechrow .top input.mname{flex:1; font-family:inherit; font-size:12px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:5px 9px}
  .mechrow .matchin{width:100%; font-family:inherit; font-size:11px; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:5px 9px; margin-bottom:8px}
  .mechrow .ctl{display:flex; align-items:center; gap:9px; flex-wrap:wrap}
  .mcats{display:flex; align-items:center; gap:6px; flex-wrap:wrap; margin-bottom:8px}
  .mcats-lbl{font-size:10px; letter-spacing:.06em; text-transform:uppercase; color:var(--ink-faint); margin-right:2px}
  .mcats-hint{font-size:10px; font-style:italic; color:var(--ink-faint)}
  .catchip{display:inline-flex; align-items:center; font-size:11px; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:10px; padding:2px 9px; cursor:pointer; user-select:none}
  .catchip:hover{border-color:var(--gold-deep)}
  .catchip.on{color:var(--bg); background:var(--gold); border-color:var(--gold-bright); font-weight:600}
  .catchip input{display:none}
  /* Display-rule rows: collapsed one-line header, expand to the full editor. */
  .drrow{padding:8px 12px}
  .drhead{display:flex; align-items:center; gap:9px; cursor:pointer}
  .drhead .sw{flex:none}
  .drcaret{color:var(--ink-faint); width:10px; font-size:10px; flex:none}
  .drswatch{width:15px; height:15px; flex:none; display:inline-flex}
  .drswatch svg{width:15px; height:15px; display:block}
  .drnm{font-weight:600; color:var(--ink); white-space:nowrap; flex:none; max-width:200px; overflow:hidden; text-overflow:ellipsis}
  .drsum{flex:1 1 auto; min-width:0; color:var(--ink-faint); font-size:11px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .drbadges{display:inline-flex; gap:4px; flex:none}
  .drbadge{font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:1px 6px; white-space:nowrap}
  .drbadge.hide{color:var(--blood-bright); border-color:var(--blood)}
  .drrow.off .drnm,.drrow.off .drsum,.drrow.off .drswatch{opacity:.45}
  .drbody{margin-top:10px; padding-top:10px; border-top:1px dotted var(--line-soft)}
  .drbody .top{align-items:center; margin-bottom:8px}
  .drord{display:inline-flex; gap:2px; flex:none}
  .drhead .delbtn{flex:none}
  .ordbtn{font-size:10px; line-height:1; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 6px; cursor:pointer}
  .ordbtn:hover{color:var(--gold-bright); border-color:var(--gold-deep)}
  .drconds{display:flex; align-items:center; gap:10px; flex-wrap:wrap; margin-bottom:8px}
  .drsel{display:inline-flex; align-items:center; gap:5px; font-size:10px; letter-spacing:.05em; text-transform:uppercase; color:var(--ink-faint)}
  .drsel select{font-family:inherit; font-size:11px; text-transform:none; letter-spacing:0; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 6px}
  .drsel select:hover{border-color:var(--gold-deep)}
  .drflag{display:inline-flex; align-items:center; gap:5px; font-size:11px; color:var(--ink-dim); cursor:pointer; user-select:none; white-space:nowrap}
  .dr-hideflag{color:var(--blood-bright)}
  .drrow.hideon{opacity:.72}
  .drrow.hideon .iconpick,.drrow.hideon .dr-color,.drrow.hideon .dr-op,.drrow.hideon .dr-size,.drrow.hideon .dr-label,.drrow.hideon .opv{opacity:.4; pointer-events:none}
  /* consolidated HP-bar card: per-rarity grid + shared geometry footer */
  .hpgrid{display:grid; grid-template-columns:30px 64px 1fr 30px 1fr; gap:9px 11px; align-items:center; padding:4px 0 2px}
  .hpgrid input[type=checkbox]{margin:0; justify-self:center}
  .hpgrid .hph{font-size:10px; letter-spacing:.06em; text-transform:uppercase; color:var(--ink-faint); text-align:right}
  .hpgrid .hph:first-child{text-align:left}
  .hpgrid .hpr{font-size:12px; color:var(--ink)}
  .hpgrid .numin{width:100%; min-width:0; padding:5px 8px}
  .hpgrid input[type=color]{width:100%}
  .hpshared{display:flex; gap:16px; flex-wrap:wrap; margin-top:10px; padding-top:11px; border-top:1px dotted var(--line-soft)}
  .hpshared label{display:flex; align-items:center; gap:7px; font-size:11px; color:var(--ink-dim)}
  .hpshared .numin{width:62px}
  .delbtn{font-family:inherit; font-size:11px; color:var(--blood-bright); background:transparent; border:1px solid var(--line); border-radius:2px; padding:4px 9px; cursor:pointer; flex:none}
  .trow-ctl{display:flex; align-items:center; gap:9px; flex:none}

  /* ── SVG icon picker (replaces the plain shape <select>): a button showing the chosen icon's
       silhouette + name, opening a shared popup grid of icon previews. ── */
  .iconpick{display:inline-flex; align-items:center; gap:6px; min-width:104px; background:#0c0a07; border:1px solid var(--line); border-radius:2px; padding:3px 7px; cursor:pointer; flex:none}
  .iconpick:hover{border-color:var(--gold-deep)}
  .iconpick .ipreview{width:15px; height:15px; flex:none; display:inline-flex; color:var(--ink)}
  .iconpick .ipreview svg{width:15px; height:15px; display:block}
  .iconpick .ipname{font-size:11px; color:var(--ink); white-space:nowrap; overflow:hidden; text-overflow:ellipsis}
  .iconpick .ipcar{margin-left:auto; color:var(--ink-faint); font-size:8px}
  #iconPop{position:fixed; z-index:1000; display:none; background:var(--panel2); border:1px solid var(--gold-deep); border-radius:4px; box-shadow:var(--shadow); padding:8px; max-height:300px; overflow:auto}
  #iconPop.open{display:block}
  /* Add-rule picker modal: browse live entities + terrain tiles. */
  #pickPop{position:fixed; inset:0; z-index:1100; display:none; background:rgba(0,0,0,.62); padding:6vh 4vw}
  #pickPop.open{display:flex; justify-content:center; align-items:flex-start}
  .pickbox{display:flex; flex-direction:column; width:min(760px,100%); max-height:88vh; background:var(--panel); border:1px solid var(--gold-deep); border-radius:6px; box-shadow:var(--shadow); overflow:hidden}
  .pickhead{display:flex; align-items:center; gap:10px; padding:12px 14px; border-bottom:1px solid var(--line)}
  .pickhead #pickSearch{flex:1; font-family:inherit; font-size:13px; color:var(--ink); background:#0c0a07; border:1px solid var(--line); border-radius:3px; padding:8px 11px}
  .pickkinds{display:inline-flex; gap:3px}
  .pickclose{font-size:13px; color:var(--ink-dim); background:transparent; border:1px solid var(--line); border-radius:3px; padding:6px 10px; cursor:pointer}
  .pickclose:hover{color:var(--blood-bright); border-color:var(--blood)}
  .picklist{overflow:auto; padding:4px 0}
  .pickrow{display:flex; align-items:center; gap:10px; padding:7px 14px; cursor:pointer; border-bottom:1px dotted var(--line-soft)}
  .pickrow:hover{background:var(--panel2)}
  .pickbadge{flex:none; font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); background:#0c0a07; border:1px solid var(--line); border-radius:8px; padding:2px 7px; min-width:58px; text-align:center}
  .pickbadge.tile{color:var(--poi); border-color:var(--poi)}
  .pickbadge.entity{color:var(--gold)}
  .pickbadge.mod{color:#26d9c0; border-color:#1c9e8c}
  .pickcount{flex:none; font-size:10px; color:var(--ink-dim); font-family:"Cinzel","Georgia",serif}
  .picknm{flex:none; font-weight:600; color:var(--ink); max-width:230px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .picksub{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .pickrar{flex:none; font-size:10px; color:var(--rare)}
  .pickempty{padding:24px 14px; color:var(--ink-faint); font-style:italic; text-align:center}
  .pickfoot{padding:9px 14px; border-top:1px solid var(--line); color:var(--ink-faint); font-size:11px}
  /* Landmarks tab rows */
  .lmrow{display:flex; align-items:center; gap:10px; padding:6px 0; border-bottom:1px dotted var(--line-soft)}
  .lmbadge{flex:none; min-width:48px; text-align:center; font-size:9px; text-transform:uppercase; letter-spacing:.05em; color:var(--ink-dim); border:1px solid var(--line); border-radius:8px; padding:2px 6px}
  .lmbadge.user{color:var(--gold); border-color:var(--gold-deep)}
  .lmbadge.hidden{color:var(--blood-bright); border-color:var(--blood)}
  .lmarea{flex:none; min-width:64px; font-size:11px; color:var(--ink-dim); font-family:"Consolas",monospace}
  .lmlabel{flex:none; width:200px}
  .lmpath{flex:1; min-width:0; color:var(--ink-faint); font-size:11px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:"Consolas",monospace}
  .lmrow.sup .lmlabel,.lmrow.sup .lmpath{opacity:.5}
  .ipop-grid{display:grid; grid-template-columns:repeat(6,38px); gap:4px}
  .ipop-cell{display:flex; flex-direction:column; align-items:center; justify-content:center; gap:3px; width:38px; height:40px; border:1px solid transparent; border-radius:3px; cursor:pointer; color:var(--ink)}
  .ipop-cell:hover{border-color:var(--gold); background:#0c0a07}
  .ipop-cell.sel{border-color:var(--gold-bright); background:#0c0a07}
  .ipop-cell svg{width:20px; height:20px; display:block}
  .ipop-cell .cn{font-size:7px; line-height:1; color:var(--ink-faint); max-width:36px; overflow:hidden; text-overflow:ellipsis; white-space:nowrap}
  .delbtn:hover{border-color:var(--blood-bright)}
  .addbtn{font-family:"Cinzel","Georgia",serif; font-size:11px; letter-spacing:.1em; color:var(--gold-bright); background:transparent; border:1px dashed var(--gold-deep); border-radius:3px; padding:8px 14px; cursor:pointer; width:100%; margin-top:4px}
  .addbtn:hover{background:rgba(200,160,73,.07)}

  /* ── dashboard nav list ── */
  .navrow{display:flex; align-items:center; gap:12px; padding:9px 12px; border:1px solid var(--line-soft); border-radius:3px; margin-bottom:6px; background:var(--panel); cursor:pointer}
  .navrow:hover{border-color:var(--gold-deep)}
  .navrow.sel{border-color:var(--gold); background:rgba(200,160,73,.07)}
  .navbtn{width:18px; height:18px; flex:none; border:1px solid var(--ink-faint); border-radius:50%; display:flex; align-items:center; justify-content:center; font-size:11px; color:#120d06; line-height:1}
  .navrow:not(.sel) .navbtn{color:var(--ink-faint)}
  .navname{flex:1; min-width:0; color:var(--ink); overflow:hidden; text-overflow:ellipsis; white-space:nowrap; font-family:"Spectral","Georgia",serif; font-size:14px}
  .navrow.sel .navname{color:var(--gold-bright)}
  .navtag{font-size:9px; letter-spacing:.12em; text-transform:uppercase; color:var(--ink-faint); border:1px solid var(--line-soft); border-radius:10px; padding:2px 8px; flex:none}
  .navdist{font-family:"Cinzel","Georgia",serif; color:var(--ink-dim); font-size:13px; min-width:48px; text-align:right; flex:none}
</style>
</head>
<body>
<div class="shell">
  <header>
    <div class="mark">
      <h1>POE2RADAR</h1>
    </div>
    <div class="hgap"></div>
    <div class="area-chip" id="areaChip">— <b>·</b></div>
    <div class="conn" id="conn"><span class="dot"></span><span id="connTxt">offline</span></div>
  </header>

  <div class="body">
    <aside>
      <div class="vital">
        <div class="vlabel"><span>Life</span><span class="num" id="hpNum">—</span></div>
        <div class="bar hp"><i id="hpBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Energy Shield</span><span class="num" id="esNum">—</span></div>
        <div class="bar es"><i id="esBar" style="width:0"></i></div>
      </div>
      <div class="vital">
        <div class="vlabel"><span>Mana</span><span class="num" id="mpNum">—</span></div>
        <div class="bar mana"><i id="mpBar" style="width:0"></i></div>
      </div>

      <div class="sect">Zone</div>
      <div class="kv"><span>Area</span><span id="kAreaName">—</span></div>
      <div class="kv"><span>Area code</span><span id="kArea">—</span></div>
      <div class="kv"><span>Act / Level</span><span id="kAlvl">—</span></div>
      <div class="kv"><span>Map open</span><span id="kMap">—</span></div>
      <div id="zoneNotes" class="znotes" hidden></div>

      <div class="sect">Census</div>
      <div class="tally">
        <div class="t"><div class="n" id="cEnt">0</div><div class="l">Entities</div></div>
        <div class="t"><div class="n" id="cPoi">0</div><div class="l">Points of Int.</div></div>
        <div class="t"><div class="n" id="cMon">0</div><div class="l">Monsters</div></div>
        <div class="t"><div class="n" id="cLm">0</div><div class="l">Landmarks</div></div>
      </div>

      <div id="monoCard" hidden>
        <div class="sect">Monolith Rewards</div>
        <div id="monoList" class="znotes" style="display:block"></div>
      </div>

      <div style="height:24px"></div>
    </aside>

    <main>
      <div class="tabs">
        <button class="tab on" data-tab="filters">Rules</button>
        <button class="tab" data-tab="landmarks">Landmarks</button>
        <button class="tab" data-tab="atlas">Atlas</button>
        <button class="tab" data-tab="expedition">Expedition</button>
        <button class="tab" data-tab="value">Item Value</button>
        <button class="tab" data-tab="waystones">地圖石</button>
        <button class="tab" data-tab="settings">Settings</button>
        <button class="tab" data-tab="livecfg">配置編輯</button>
      </div>

      <section class="view" data-view="filters">
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Display Rules <span class="tag">&middot; one ordered ruleset &mdash; first match wins</span></h3>
            <div class="row"><div class="rl hint-row">The single source of truth for how every entity draws. Each entity is matched <b>top&ndash;to&ndash;bottom</b>; the <b>first enabled rule that matches</b> decides everything &mdash; its icon &amp; color, whether it&rsquo;s hidden, whether it shows an HP bar, and whether it&rsquo;s auto-pathed. Reorder with &#9650;/&#9660; to change precedence. A rule matches on any mix of <i>type, metadata terms, monster mods (auras/buffs), rarity, reaction, life, chest/POI/encounter state</i>; a blank condition means &ldquo;any&rdquo;. No more conflicting filters &mdash; if two rules could match, the higher one wins.</div></div>
            <div id="drList"></div>
            <div class="controls" style="margin:8px 0 0">
              <button class="addbtn" id="drPick" style="width:auto;margin:0;padding:9px 16px">+ Add from game data…</button>
              <button class="addbtn" id="drAdd" style="width:auto;margin:0;padding:9px 16px">+ Add blank rule</button>
            </div>
          </div>
          <div class="card" style="grid-column:1/-1">
            <h3>Hidden <span class="tag">&middot; cull entirely from radar, list &amp; nav</span></h3>
            <div class="row"><div class="rl hint-row">A stronger cut than a Hide rule: entities whose metadata contains a pattern (or matches a <code>*</code>/<code>?</code> glob) are removed <i>everywhere</i> &mdash; overlay, entity list, and navigation &mdash; before the display rules even run.</div></div>
            <div id="hideList" class="controls" style="margin:8px 0 14px"></div>
            <div class="controls" style="margin:0">
              <input type="search" id="hidePattern" placeholder="pattern or glob to hide (e.g. AbyssCrack, *Daemon*)">
              <button class="addbtn" id="hideAdd" style="width:auto;margin:0;padding:8px 16px">+ Hide</button>
            </div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgF">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="landmarks" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3>Landmarks <span class="tag">&middot; curated map labels &mdash; view, fix, share</span></h3>
            <div class="row"><div class="rl hint-row">The built-in &ldquo;known&rdquo; map features (boss arenas, exits, loot, waypoints&hellip;), labelled per area. Rename a wrong label, add your own, or hide a bad entry. <b>Export</b> a corrected list to share or submit for baking into a release; <b>Import</b> to load one. (For how a tile <i>draws</i> — icon/color/hide — use a Tile rule on the Rules tab; this is just the labels.)</div></div>
            <div class="controls" style="margin:6px 0 12px">
              <input type="search" id="lmSearch" placeholder="filter by area / tile / label…">
              <button class="chip on" id="lmAreaOnly">This area only</button>
              <span style="flex:1"></span>
              <button class="addbtn" id="lmImport" style="width:auto;margin:0;padding:8px 14px">Import…</button>
              <button class="addbtn" id="lmExport" style="width:auto;margin:0;padding:8px 14px">Export</button>
            </div>
            <div id="lmList"></div>
            <div class="mechrow">
              <div class="top">
                <input class="mname" id="lmArea" placeholder="area (e.g. P2_3, or *)" style="max-width:150px">
                <input class="mname" id="lmPat" placeholder="tile path / pattern">
                <input class="mname" id="lmLabel" placeholder="label">
                <button class="addbtn" id="lmAdd" style="width:auto;margin:0;padding:8px 16px">+ Add</button>
              </div>
            </div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsgL">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="atlas" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Atlas
              <span class="tag" id="atlasStatus">&mdash;</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasRefresh" title="Re-read the open Atlas">&#8635; Refresh</button>
              <button class="chip" id="atlasHelp" title="How it works" style="width:28px;padding:6px 0;text-align:center">?</button>
            </h3>

            <!-- help popover (collapsed by default) -->
            <div id="atlasHelpBox" hidden class="hint-row" style="margin:0 0 10px;padding:9px 11px;border:1px solid var(--line);border-radius:6px;line-height:1.6">
              Open the Atlas in-game, then <b>Refresh</b>. Each row is a map type or rolled content read from memory.
              Per row toggle <b>&#9745; Highlight</b> (ring it in-game), <b style="color:#3ddc97">&#8674; Nav</b> (draw a route to it),
              <b style="color:#e0b341">&#10148; Arrow</b> (edge pointer when off-screen) &mdash; independent. Click any column header to sort.
              Hover a tile in-game + press the configured Atlas Inspect shortcut to inspect it.
            </div>

            <!-- quick presets -->
            <div class="controls" id="atlasPresets" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <span class="hint-row" style="opacity:.7;margin-right:2px">Quick&nbsp;set:</span>
              <button class="chip" data-preset="castles">Castles</button>
              <button class="chip" data-preset="outposts">Outposts</button>
              <button class="chip" data-preset="citadels">&#9733; Citadels</button>
              <button class="chip" data-preset="deadly">&#9760; Deadly Boss</button>
              <button class="chip" data-preset="bosses">Bosses</button>
              <button class="chip" data-preset="towers">Towers</button>
              <button class="chip" data-preset="uniques">Uniques</button>
            </div>

            <!-- display options (#3 declutter / #5 content icons) — persisted via /api/settings -->
            <div class="controls" id="atlasOpts" style="gap:14px;margin:0 0 8px;flex-wrap:wrap;font-size:12px">
              <label title="Hide maps you've already completed (declutter)"><input type="checkbox" data-atset="atlasHideCompleted"> Hide completed</label>
              <label title="Hide maps you can run right now"><input type="checkbox" data-atset="atlasHideAccessible"> Hide accessible</label>
              <label title="Draw in-game content art above tracked + fogged maps"><input type="checkbox" data-atset="atlasShowContentIcons"> Content icons</label>
              <label title="Content icon size (px)">Icon size <input type="number" data-atset="atlasContentIconSize" min="12" max="64" step="1" style="width:56px"></label>
              <label title="Spacing of the directional arrows along routes">Arrow spacing <input type="number" data-atset="atlasRouteArrowSpacing" min="1.5" max="18" step="0.5" style="width:56px"></label>
            </div>

            <!-- active rules (removable chips) -->
            <div id="atlasActive" style="margin:0 0 8px"></div>

            <!-- group filter + search -->
            <div class="controls" style="gap:6px;margin:0 0 8px;flex-wrap:wrap">
              <button class="chip on" data-group="all">All</button>
              <button class="chip" data-group="Kind">Kind</button>
              <button class="chip" data-group="Type">Type</button>
              <button class="chip" data-group="Content">Content</button>
              <button class="chip" data-group="Map">Map</button>
              <span style="flex:1"></span>
              <button class="chip" id="atlasHlSelOnly">Active only</button>
              <button class="chip" id="atlasHlClear">Clear all</button>
              <input type="search" id="atlasHlFilter" placeholder="search&hellip;" style="width:160px">
            </div>

            <div id="atlasHlTable" style="max-height:460px;overflow:auto;border:1px solid var(--line);border-radius:6px">
              <span class="hint-row" style="padding:8px;display:block">Open the Atlas in-game + Refresh to list filters.</span>
            </div>
          </div>

          <!-- #7 colour groups: a named set of map names that all draw in one ring/label colour. -->
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px">Map colour groups
              <span class="hint-row" style="opacity:.7;font-weight:400">recolour a whole category at once (Citadels, Halls, Uniques&hellip;)</span>
              <span style="flex:1"></span>
              <button class="chip" id="atlasGroupAdd">+ Add group</button>
            </h3>
            <div id="atlasGroups"></div>
          </div>
        </div>
      </section>

      <section class="view" data-view="expedition" hidden>
        <div class="panel-grid">
          <div class="card" style="grid-column:1/-1">
            <h3 style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">Expedition Explosive Planner
              <span class="tag" id="expStatus">no encounter</span>
              <span style="flex:1"></span>
              <button class="addbtn" id="expStart" style="width:auto;margin:0;padding:7px 14px">&#9654; Start Search</button>
              <button class="chip" id="expStop" style="padding:7px 12px" hidden>&#9632; Stop</button>
              <button class="chip" id="expClear" style="padding:7px 12px">&#10005; Clear</button>
            </h3>
            <div class="row"><div class="rl hint-row">All Expedition settings and scoring live here in the web app. The in-game overlay strictly renders <b>explosive blast circles, pathing lines (#1&ndash;#N), and red X markers on avoided remnants</b>.</div></div>
            <div id="expSummary" class="controls" style="margin:6px 0 10px;gap:10px;flex-wrap:wrap"></div>
            <div id="expStepsWrap" hidden>
              <div style="font-size:12px;opacity:.75;margin:6px 0 4px" id="expScoreHdr"></div>
              <div style="overflow-x:auto"><table id="expStepsTbl" style="width:100%;border-collapse:collapse;font-size:12px;font-family:monospace"></table></div>
            </div>
            <div id="expRemnantsWrap" hidden style="margin-top:10px">
              <div style="font-size:12px;opacity:.75;margin-bottom:4px">Detected Remnants in Area</div>
              <div id="expRemnantsList" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(290px,1fr));gap:6px;font-size:11px"></div>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Bricking / Danger Remnants <span class="tag">&middot; avoided by planner &amp; marked with a red X</span></h3>
            <div class="row"><div class="rl hint-row">Toggle mods that brick or threaten your build. Highlighted with a dot when present in your current Expedition.</div></div>
            <div id="expDangerChips" class="controls" style="flex-wrap:wrap;gap:6px;margin-top:6px"></div>
          </div>

          <div class="card">
            <h3>Overlay &amp; Explosives</h3>
            <div class="row"><div class="rl">Enable Expedition overlay</div>
              <label class="sw"><input type="checkbox" data-exp="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Planned explosive circles<small>purple blast rings for suggested placements</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="plannedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlannedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Placed explosive circles<small>live blast rings for charges you placed</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="placedCircleColor"><label class="sw"><input type="checkbox" data-exp="showPlacedCircles"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Merge overlapping circles<small>draw outer perimeter only</small></div>
              <label class="sw"><input type="checkbox" data-exp="mergeOverlappingCircles"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Pathing in 3D world<small>connect Detonator &rarr; #1 &rarr; #N</small></div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="worldPathColor"><label class="sw"><input type="checkbox" data-exp="showPathInWorld"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Pathing on large map</div>
              <span class="trow-ctl"><input type="color" class="i-color" data-expc="mapPathColor"><label class="sw"><input type="checkbox" data-exp="showPathOnMap"><span class="track"></span><span class="knob"></span></label></span></div>
            <div class="row"><div class="rl">Red X on bricking remnants<small>shows why the path curves away</small></div>
              <label class="sw"><input type="checkbox" data-exp="showWarningRemnants"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide A* nav lines in Grand Expeditions<small>keeps monolith reward values visible without path clutter</small></div>
              <label class="sw"><input type="checkbox" data-exp="hideNavPathsInExpedition"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Calculate path hotkey<small>starts the read-only explosive planner during an active Expedition</small></div>
              <select class="numin" style="width:100px" data-exps="calculateHotkey">
                <option value="None">None</option><option value="F1">F1</option><option value="F2">F2</option>
                <option value="F3">F3</option><option value="F4">F4</option><option value="F5">F5</option>
                <option value="Insert">Insert</option><option value="Home">Home</option><option value="End">End</option>
                <option value="PageUp">PageUp</option><option value="PageDown">PageDown</option><option value="Pause">Pause</option>
                <option value="Numpad0">NumPad 0</option><option value="Numpad5">NumPad 5</option>
              </select></div>
            <div class="row"><div class="rl hint-row">A shortcut already assigned to another action is rejected. NumPad 1/2/3/4/6/7/8/9, Multiply and Divide are reserved for radar adjustments.</div></div>
            <div class="row"><div class="rl hint-row" id="expHotkeyStatus" role="status" hidden></div></div>
            <div class="row"><div class="rl">Explosives override<small>0 = auto-read from HUD</small></div>
              <input class="numin" type="number" step="1" min="0" max="40" data-expn="explosivesOverride"></div>
            <div class="row"><div class="rl">Radius override (grid)<small>0 = auto (30 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="200" data-expn="radiusOverrideGrid"></div>
            <div class="row"><div class="rl">Range override (grid)<small>0 = auto (87 + area %)</small></div>
              <input class="numin" type="number" step="1" min="0" max="300" data-expn="rangeOverrideGrid"></div>
            <div class="row"><div class="rl">Search time (seconds)</div>
              <input class="numin" type="number" step="0.5" min="0.5" max="30" data-expn="maxSearchSeconds"></div>
            <div class="row"><div class="rl">Search threads</div>
              <input class="numin" type="number" step="1" min="1" max="4" data-expn="searchThreads"></div>
          </div>

          <div class="card">
            <h3>Target Weights</h3>
            <div class="row"><div class="rl">Monolith value weight (per 1 ex)<small>high-value monoliths (e.g. 222 ex) pull the explosive path</small></div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="monolithExWeight"></div>
            <div class="row"><div class="rl">Runic Monster (map)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterWeight"></div>
            <div class="row"><div class="rl">Runic Monster (logbook)</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="runicMonsterLogbookWeight"></div>
            <div class="row"><div class="rl">Normal Monster</div><input class="numin" type="number" step="0.1" min="0" max="10" data-expn="normalMonsterWeight"></div>
            <div class="row"><div class="rl">Currency Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestCurrencyWeight"></div>
            <div class="row"><div class="rl">League / Artifact Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestLeagueWeight"></div>
            <div class="row"><div class="rl">Waystone / Map Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestMapsWeight"></div>
            <div class="row"><div class="rl">Unique Chest</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestUniquesWeight"></div>
            <div class="row"><div class="rl">Other Chests</div><input class="numin" type="number" step="0.1" min="0" max="20" data-expn="chestOtherWeight"></div>
            <div class="row"><div class="rl">Logbook Cave (Runic &times; / Artifact &times;)</div>
              <span class="trow-ctl"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveRunicMul" style="width:54px"><input class="numin" type="number" step="1" min="0" max="20" data-expn="logbookCaveArtifactMul" style="width:54px"></span></div>
            <div class="row"><div class="rl">Logbook Boss (Runic &times;)</div><input class="numin" type="number" step="1" min="0" max="30" data-expn="logbookBossRunicMul"></div>
            <div class="controls" style="margin-top:10px">
              <button class="chip" id="expReset">Reset Defaults</button>
              <span class="saved" id="savedMsgExp">&#10003; saved</span>
            </div>
          </div>

          <div class="card" style="grid-column:1/-1">
            <h3>Remnant Upside Modifiers <span class="tag">&middot; Multiplier &times; (1 + Increase) applied to same &amp; later explosives</span></h3>
            <div id="expUpsideTable" style="display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:8px;margin-top:6px"></div>
          </div>
        </div>
      </section>

      <section class="view" id="ws" data-view="waystones" hidden>
        <div class="card">
          <div class="ws-top"><h3>地圖石檢查</h3>
            <label><input type="checkbox" id="wsOn"> 遊戲內 Ctrl+C 檢查</label>
            <label><input type="checkbox" id="wsBatch"> 自動標記背包與倉庫</label>
            <span id="wsMsg" role="status"></span></div>
          <label><input id="wsYield" type="checkbox"> 使用純收益評分</label>
          <p id="wsYieldInfo">只看掉落收益，不扣難度。所有已識別的換界石均顯示分數，低於 20 分為灰色，20 分起為藍色。未鑑定或資料不完整顯示 ?。Ctrl+C 可查任何一張。取消勾選後恢復個人方案。</p>
          <p id="wsLegacy">開啟背包或倉庫即可查看可見格子。紅色 × 避開，黃色 ! 注意，綠色 + 偏好，灰色 · 未命中，? 未鑑定或讀取不完整。批量比對支援常用繁中關鍵字及英文詞綴，無法涵蓋所有自訂文字。綠色不保證安全。</p>
          <p>在遊戲中將游標移到地圖石上，按 Ctrl+C 查看結果。只在遊戲位於前景按下快捷鍵後檢查新複製的文字，包含未標明來源的內容。排除其他程式視窗，不保存剪貼簿內容。</p>
          <div class="ws-actions">
            <select id="wsPick" aria-label="方案"></select>
            <input id="wsName" maxlength="32" aria-label="方案名稱">
            <button id="wsNew">複製方案</button><button id="wsDelete">刪除方案</button>
            <button id="wsSave">儲存並套用</button>
          </div>
          <div class="ws-cols">
            <div>
              <label for="wsRules">偏好評分 · 每個方案獨立保存</label>
              <textarea id="wsRules" spellcheck="false" maxlength="4000" placeholder="貼上評分文字，留空沿用原本的關鍵字角標"></textarea>
            </div>
            <div>
              <p id="wsReason">以一般刷寶、深淵、裂痕及探險攻略的推薦頻率，按每條詞綴的典型加成換算。這是選圖參考分數，並非實際掉落率。</p>
              <div id="wsCustomHelp"><div class="ws-actions"><button id="wsExample">載入黑武僧範例</button><button data-wscopy="wsRules">複製評分文字</button></div>
              <p>五項權重都要填，不計分填 0。每 1% 乘以權重，再加減命中的詞綴分數，每個關鍵字只計一次。建議使用繁中短詞，批量檢查僅支援已知對照及英文詞綴。</p>
              <p>顏色使用 #RRGGBB，數字為該顏色的最低分，須包含 0。總分四捨五入至 0–999。以 # 開頭的行是註解。</p>
              </div><div id="wsBands"></div><p id="wsError" role="alert"></p>
              <p id="wsCustomNote">啟用評分後，背包與倉庫角標改為彩色分數。下方關鍵字仍用於單張提醒與搜尋，不影響分數。</p>
            </div>
          </div>
          <div id="wsKeywords"><p>每行一個關鍵字，使用遊戲實際文字，不含變動數字。未命中不代表安全。預設為繁中範例，可改成簡中或英文。切換方案後按儲存才會生效。</p>
          <div class="ws-cols">
            <label style="color:#ff9283">避開 · 命中任一條即警告<textarea id="wsBlock" maxlength="2000"></textarea></label>
            <label style="color:#ffd073">注意 · 只提醒，不排除<textarea id="wsWarn" maxlength="2000"></textarea></label>
            <label style="color:#90e6b5">偏好 · 想要的詞綴<textarea id="wsPrefer" maxlength="2000"></textarea></label>
          </div></div>
        </div>
        <div id="wsSearch" class="card" style="margin-top:16px">
          <h3>倉庫批量篩選</h3>
          <p>在地圖石倉庫貼上搜尋式。第一行排除禁用詞，第二行另需符合偏好。若超過遊戲搜尋欄長度，請縮短關鍵字。</p>
          <label><input type="checkbox" id="wsAll"> 必須符合全部偏好（預設任一）</label>
          <div class="ws-output"><span>僅排除</span><input readonly id="wsSafe"><small id="wsSafeN"></small><button data-wscopy="wsSafe">複製</button></div>
          <div class="ws-output"><span>加偏好</span><input readonly id="wsGood"><small id="wsGoodN"></small><button data-wscopy="wsGood">複製</button></div>
          <p id="wsHint"></p>
        </div>
        <div class="card" style="margin-top:16px">
          <h3>詞綴試配</h3>
          <p>貼上遊戲複製的物品文字，檢查關鍵字是否匹配。文字只留在本頁。</p>
          <textarea id="wsPaste" placeholder="在此貼上物品文字"></textarea>
          <div id="wsScore" aria-live="polite"></div>
          <p id="wsPreview" aria-live="polite"></p>
        </div>
      </section>
      <section class="view" id="livecfg" data-view="livecfg" hidden>
        <div class="card">
          <h3>配置編輯</h3>
          <div class="tools">
            <select id="cfgFile" aria-label="選擇設定檔">
              <option value="markers">地圖標記 · markers.json</option>
              <option value="stone-score">换界石阶段 · stone-score.json</option>
              <option value="tablets">先行者碑牌 · tablets.json</option>
              <option value="waystones">換界石 · waystones.json</option>
              <option value="terrain">地形與輪廓 · terrain.json</option>
              <option value="hotkeys">快捷鍵 · hotkeys.json</option>
              <option value="display">顯示 · display.json</option>
              <option value="diagnostics">数据诊断 · 資料診斷 · diagnostics.json</option>
            </select>
            <button id="cfgReload">重新載入</button><button id="cfgUndo">還原上一版</button>
          </div>
          <p id="cfgHelp"></p>
          <p>Ctrl+F 搜尋簡中、繁中或英文，例如「祭坛」「深淵」「Strongbox」。// 說明只供閱讀，儲存時自動移除。</p>
          <div class="workspace">
          <div>
          <textarea id="cfgText" aria-label="JSON 設定內容" spellcheck="false" autocapitalize="off" autocomplete="off"></textarea>
          <div class="tools">
            <button id="cfgSave">儲存並套用</button><button id="cfgCheck">校驗</button>
            <span id="cfgState" role="status" aria-live="polite"></span>
          </div>
          <p>Ctrl+S 儲存。外部修改會自動套用，內容有誤時保留上一次有效設定。還原僅影響目前檔案。</p>
          </div>
          <div>
            <div class="tools">
              <b>即時預覽</b>
              <label><input type="checkbox" id="cfgLight">亮背景</label>
              <label><input type="checkbox" id="cfgLabels" checked>示例名稱</label>
              <label><input type="checkbox" id="cfgFit" checked>自動置中</label>
            </div>
            <canvas id="cfgCanvas" width="500" height="500" aria-label="地形輪廓與常用標記示例"></canvas>
            <div id="cfgNote" role="status"></div>
            <div id="cfgBadges"></div>
          </div>
          </div>
        </div>
      </section>
      <section class="view" data-view="settings" hidden>
        <div class="panel-grid">
          <div class="card" id="upstreamReleaseCard" style="grid-column:1/-1" hidden>
            <h3>Author release available</h3>
            <div class="row"><div class="rl" id="upstreamReleaseText"></div>
              <a id="upstreamReleaseLink" target="_blank" rel="noopener noreferrer" style="color:var(--poi)">View the original release</a></div>
          </div>
          <div class="card">
            <h3>Radar Display</h3>
            <div class="row"><div class="rl">Highest Decay<small>Mark the visible enemy with the most Decay. Display only.</small></div>
              <label class="sw"><input type="checkbox" data-set="showDecay"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show terrain<small>walkable-terrain bitmap</small></div>
              <label class="sw"><input type="checkbox" data-set="showTerrain"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Current layer only<small>Switch between the connected area and the full radar without changing zoom or position.</small></div>
              <label class="sw"><input type="checkbox" data-set="radarCurrentLayerOnly"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Distant entities<small>Read the sleeping entity map for far monsters, chests and Abyss markers (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showDistantEntities"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Remember Abyss markers<small>retain observed pits, cracks and depths entrances until leaving the area; display rules still apply</small></div>
              <label class="sw"><input type="checkbox" data-set="rememberAbyssMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Room landmarks<small>Discover campaign objectives from AreaGraph rooms (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="showRoomLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Community landmarks<small>additional area-scoped tile and live entity targets</small></div>
              <label class="sw"><input type="checkbox" data-set="showCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Auto-select community targets<small>on first area entry when category Auto-Radar is off</small></div>
              <label class="sw"><input type="checkbox" data-set="autoRouteCommunityLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Clean objective markers<small>prefer precise live targets, suppress duplicates and retire completed objectives</small></div>
              <label class="sw"><input type="checkbox" data-set="cleanObjectiveMarkers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Battlefield advisor<small>Suggest troop placement from enemy traits, tags and resistances (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldAdvisorEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Reserve siege slot<small>Reserve B3 for siege in the placement plan</small></div>
              <label class="sw"><input type="checkbox" data-set="battlefieldReserveSiege"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Trial of the Sekhemas<small>Recommended floor route and trial objective markers</small></div>
              <label class="sw"><input type="checkbox" data-set="sekhemasAdvisorEnabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Sekhemas room preference</div><select class="numin selin" data-set="sekhemasProfile">
              <option value="Balanced">Balanced</option><option value="PreserveHonour">Preserve honour</option><option value="Rewards">Rewards</option><option value="NoHit">No-hit</option>
            </select></div>
            <div class="row"><div class="rl">Show player blip<small>blue dot marking your own position</small></div>
              <label class="sw"><input type="checkbox" data-set="showPlayerBlip"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Always show overlay<small>draw even when PoE2 isn&rsquo;t focused (e.g. while tweaking this dashboard); auto-flask stays focus-gated</small></div>
              <label class="sw"><input type="checkbox" data-set="alwaysShowOverlay"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Hide junk entities<small>suppress cosmetic / FX / daemon dots</small></div>
              <label class="sw"><input type="checkbox" data-set="hideJunk"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Navigation paths<small>draw A&#42; routes to selected landmarks</small></div>
              <label class="sw"><input type="checkbox" data-set="showPath"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Partial navigation routes<small>stop at the closest reachable point if a full path is unavailable</small></div>
              <label class="sw"><input type="checkbox" data-set="allowPartialRoutes"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Curated landmark names<small>community labels (boss / reward / exits)</small></div>
              <label class="sw"><input type="checkbox" data-set="useCuratedLandmarks"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Overlay FPS cap<small>lower = less load on the game; 60 is smooth for a radar (15&ndash;360)</small></div>
              <input class="numin" type="number" step="1" min="15" max="360" data-set="fpsCap"></div>
          </div>
          <div class="card">
            <h3>Campaign Auto-Radar</h3>
            <div class="row"><div class="rl">Automatic routes<small>includes room and community objectives; updates as targets are discovered</small></div><label class="sw"><input type="checkbox" data-ar="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Exits &amp; entrances</div><label class="sw"><input type="checkbox" data-ar="transitions"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Bosses</div><label class="sw"><input type="checkbox" data-ar="bosses"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Waypoints</div><label class="sw"><input type="checkbox" data-ar="waypoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Checkpoints</div><label class="sw"><input type="checkbox" data-ar="checkpoints"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Campaign rewards<small>passives, permanent bonuses and quest rewards</small></div><label class="sw"><input type="checkbox" data-ar="rewards"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Mechanics</div><label class="sw"><input type="checkbox" data-ar="mechanics"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Manual route choices remain available. The Clear routes shortcut clears selections and pauses Auto-Radar for this instance. Toggle Auto-Radar to resume.</div></div>
          </div>
          <div class="card">
            <h3>Monster HP Bars <span class="tag">&middot; by rarity</span></h3>
            <div class="row"><div class="rl hint-row">Toggle the bar on/off per rarity with the <b>On</b> checkbox &mdash; uncheck all to disable HP bars entirely, or leave only the rarities you want. The rest sets the bar <i>geometry</i> per rarity.</div></div>
            <div class="hpgrid">
              <span class="hph">On</span><span class="hph">Rarity</span><span class="hph">Width</span><span class="hph">Border</span><span class="hph">Thick</span>
              <input type="checkbox" data-set="hpBarNormal">
              <span class="hpr">Normal</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthNormal">
              <input type="color" class="i-color" data-hpcolor="borderColorNormal">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderNormal">
              <input type="checkbox" data-set="hpBarMagic">
              <span class="hpr" style="color:var(--magic)">Magic</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthMagic">
              <input type="color" class="i-color" data-hpcolor="borderColorMagic">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderMagic">
              <input type="checkbox" data-set="hpBarRare">
              <span class="hpr" style="color:var(--rare)">Rare</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthRare">
              <input type="color" class="i-color" data-hpcolor="borderColorRare">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderRare">
              <input type="checkbox" data-set="hpBarUnique">
              <span class="hpr" style="color:var(--unique)">Unique</span>
              <input class="numin" type="number" step="1" min="4" data-hp="widthUnique">
              <input type="color" class="i-color" data-hpcolor="borderColorUnique">
              <input class="numin" type="number" step="0.5" min="0" max="20" data-hp="borderUnique">
            </div>
            <div class="hpshared">
              <label>Height<input class="numin" type="number" step="1" min="1" max="30" data-hp="height"></label>
              <label>Offset X<input class="numin" type="number" step="1" data-hp="offsetX"></label>
              <label>Offset Y<input class="numin" type="number" step="1" data-hp="offsetY"></label>
            </div>
            <div class="row"><div class="rl hint-row">Bar fill follows the monster icon color; set border color &amp; thickness per rarity (thickness 0 = no border). Offset Y negative = above the mob.</div></div>
          </div>
          <div class="card">
            <h3>Terrain <span class="tag">&middot; walkable overlay</span></h3>
            <div class="row"><div class="rl">Interior fill<small>wash over walkable cells</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="interiorColor">
                <input type="range" class="op" min="0" max="100" data-topacity="interiorOpacity">
                <span class="opv" data-topv="interiorOpacity">—</span></span></div>
            <div class="row"><div class="rl" style="color:var(--poi)">Wall edge<small>outlines around rooms</small></div>
              <span class="trow-ctl">
                <input type="color" class="i-color" data-tcolor="edgeColor">
                <input type="range" class="op" min="0" max="100" data-topacity="edgeOpacity">
                <span class="opv" data-topv="edgeOpacity">—</span></span></div>
            <div class="row"><div class="rl hint-row">Edits rebuild the terrain bitmap; use &ldquo;Show terrain&rdquo; above to hide it entirely.</div></div>
          </div>
          <div class="card" id="rbEditor" hidden>
            <div class="rb-head"><h3>Rainbow outline</h3><span class="pill" id="rbCount"></span></div>
            <div class="rb-colors" id="rbColors" role="group" aria-label="Rainbow colors"></div>
            <div class="rb-controls">
              <div id="rbWheel" tabindex="0" role="slider" aria-label="Hue and saturation" aria-valuemin="0" aria-valuemax="360">
                <span id="rbPointer"></span>
              </div>
              <div class="rb-fields">
                <label for="rbHex">HEX <input class="numin" id="rbHex" maxlength="7" autocomplete="off" spellcheck="false"></label>
                <label for="rbValue"><span>Brightness</span><output id="rbPercent"></output></label>
                <input type="range" min="0" max="100" id="rbValue">
                <div id="rbSample" title="Outline on dark and light backgrounds"></div>
              </div>
            </div>
            <div class="rb-tools">
              <button id="rbAdd" type="button">Add color</button>
              <button id="rbRemove" type="button">Remove color</button>
              <button id="rbReset" type="button">Restore colors</button>
            </div>
            <div class="row"><div class="rl hint-row">Select a color, then drag on the wheel. The center is white. Colors play in order and save automatically.</div></div>
            <div id="rbFailure" role="alert" hidden>Could not save colors. Try again.</div>
          </div>
          <div class="card">
            <h3>Map Calibration</h3>
            <div class="row"><div class="rl">Scale multiplier<small>projection scale relative to the fixed map reference</small></div>
              <input class="numin" type="number" min="0.05" max="5" step="0.01" data-set="scaleMul"></div>
            <div class="row"><div class="rl hint-row">Uses a fixed 0.5 reference zoom; in-game map zoom and pan do not affect the radar.</div></div>
            <div class="row"><div class="rl">Offset X</div><input class="numin" type="number" step="1" data-set="offX"></div>
            <div class="row"><div class="rl">Offset Y</div><input class="numin" type="number" step="1" data-set="offY"></div>
            <div class="row"><div class="rl">Radar map opacity<small>100% = fully visible</small></div>
              <span style="display:flex;align-items:center;gap:8px"><input class="opacityin" type="range" min="0" max="100" step="1" data-set="radarMapOpacity"><span id="radarOpacityValue">100%</span></span></div>
            <div class="row"><div class="rl hint-row">With Num Lock on and the game focused: NumPad 8/4/6/2 moves the map by 20 px; 7/9 changes opacity by 5%; 1/3 changes scale by 0.05 per press. Tap NumPad Multiply (×) to cycle the outline through your chosen color, dark navy, bright yellow and your rainbow palette. Each color holds for 0.8 s and blends for 0.2 s. Tap NumPad Divide (÷) to freeze or resume. Returning to rainbow mode starts it moving again.</div></div>
            <div class="row"><div class="rl hint-row">Changes apply live. You can also adjust scale, position, and opacity with the NumPad shortcuts while the game is focused.</div></div>
          </div>
          <div class="card">
            <h3>Hotkeys</h3>
            <div class="row"><div class="rl">Toggle radar map<small>independent of the in-game map</small></div><input class="numin hotkeyin" maxlength="3" data-set="radarToggleKey"></div>
            <div class="row"><div class="rl">Toggle current layer / full map</div><input class="numin hotkeyin" maxlength="3" data-set="radarLayerKey"></div>
            <div class="row"><div class="rl">Add nearest route target</div><input class="numin hotkeyin" maxlength="3" data-set="addNearestKey"></div>
            <div class="row"><div class="rl">Clear route targets</div><input class="numin hotkeyin" maxlength="3" data-set="clearPathsKey"></div>
            <div class="row"><div class="rl">Quit overlay</div><input class="numin hotkeyin" maxlength="3" data-set="quitKey"></div>
            <div class="row"><div class="rl">Inspect Atlas tile</div><input class="numin hotkeyin" maxlength="3" data-set="atlasInspectKey"></div>
            <div class="row"><div class="rl">Open dashboard</div><input class="numin hotkeyin" maxlength="3" data-set="dashboardKey"></div>
            <div class="row"><div class="rl hint-row">Enter F1–F12, A–Z, or 0–9. Duplicate keys and the fixed radar NumPad keys are rejected; accepted changes take effect immediately.</div></div>
            <div class="row"><div class="rl hint-row" id="hotkeyStatus" role="status" hidden></div></div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg">&#10003; saved to config</span></div>
      </section>

      <section class="view" data-view="value" hidden>
        <div class="panel-grid">
          <!-- Shared pricing config: applies to BOTH the ground overlay and the hover chip. -->
          <div class="card" style="grid-column:1/-1">
            <h3>General Pricing <span class="tag">&middot; poe.ninja</span></h3>
            <div class="row"><div class="rl hint-row">These apply to <b>everything priced</b> below &mdash; ground loot, hover, monolith &amp; ritual rewards. Prices come from poe.ninja for the detected league.</div></div>
            <div class="row"><div class="rl">Price league<small>leave blank to auto-detect your league (HC/SC/Standard) from the game</small></div>
              <input class="numin" type="text" id="giLeague" data-gi="league" placeholder="auto-detect" style="width:200px"></div>
            <div class="row"><div class="rl">Low-listing warning<small>flag a price backed by fewer than N live listings with a &ldquo;?&rdquo; (possible mislisting). 0 = never flag</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="minQuantity"></div>
            <div class="row"><div class="rl hint-row">Pricing status: <span id="priceStatus" style="color:var(--ink-dim)">&mdash;</span></div></div>
          </div>

          <!-- Ground loot value labels. -->
          <div class="card">
            <h3>Ground Loot</h3>
            <div class="row"><div class="rl">Show ground loot value<small>draw a value label over dropped items on the map</small></div>
              <label class="sw"><input type="checkbox" data-gi="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Show a label for these categories:</div></div>
            <div class="chips" id="giCats">
              <span class="chip" data-gicat="Uniques">Uniques</span>
              <span class="chip" data-gicat="Currency">Currency</span>
              <span class="chip" data-gicat="Forgemarks">Forgemarks</span>
              <span class="chip" data-gicat="Runes">Runes</span>
              <span class="chip" data-gicat="SoulCores">Soul Cores</span>
              <span class="chip" data-gicat="UncutGems">Uncut Gems</span>
              <span class="chip" data-gicat="Essences">Essences</span>
              <span class="chip" data-gicat="Fragments">Fragments</span>
              <span class="chip" data-gicat="Tablets">Tablets</span>
              <span class="chip" data-gicat="Delirium">Delirium</span>
              <span class="chip" data-gicat="Idols">Idols</span>
              <span class="chip" data-gicat="Abyss">Abyss</span>
              <span class="chip" data-gicat="Ritual">Ritual</span>
              <span class="chip" data-gicat="Breach">Breach</span>
              <span class="chip" data-gicat="Expedition">Expedition</span>
            </div>
            <div class="row"><div class="rl hint-row">Minimum value to show, per bucket (Ex) &mdash; drops below the floor are hidden:</div></div>
            <div class="row"><div class="rl">Uniques min<small>hide uniques under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="uniqueMinEx"></div>
            <div class="row"><div class="rl">Currency min<small>hide currency under this (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="currencyMinEx"></div>
            <div class="row"><div class="rl">Other min<small>runes / essences / fragments / … (Ex)</small></div>
              <input class="numin" type="number" step="0.1" min="0" data-gi="otherMinEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>border/emphasis at or above this value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-gi="highlightMinEx"></div>
            <div class="row"><div class="rl">Currency-relative price colours<small>gray, green, yellow, cyan and magenta using Chaos and Divine exchange rates</small></div>
              <label class="sw"><input type="checkbox" data-gi="useCurrencyPriceTiers"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl hint-row">Unidentified uniques reveal their NAME + value; everything else (identified uniques, currency, runes, essences, …) shows the value only.</div></div>
          </div>

          <!-- Hover price chip (any item UI). -->
          <div class="card">
            <h3>Vendor &amp; stash highlights</h3>
            <div class="row"><div class="rl">Enable item highlights<small>show matching item borders in vendor and stash grids</small></div>
              <label class="sw"><input type="checkbox" data-ih="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Vendor</div><label class="sw"><input type="checkbox" data-ih="highlightNpc"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Stash</div><label class="sw"><input type="checkbox" data-ih="highlightStash"><span class="track"></span><span class="knob"></span></label></div>
            <div id="ihRules"></div>
            <button type="button" class="chip" id="ihAdd">+ Add highlight rule</button>
          </div>
          <div class="card">
            <h3>Rare gear build fit</h3>
            <div class="row"><div class="rl">Show build fit on hover<small>estimate how well rolled affixes suit bundled community build profiles</small></div>
              <label class="sw"><input type="checkbox" data-rare="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Candidate score</div><input class="numin" type="number" min="1" max="30" step="0.5" data-rare="minScore"></div>
            <div class="row"><div class="rl">Flag high-level unidentified bases</div><label class="sw"><input type="checkbox" data-rare="unidTopBases"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum item level</div><input class="numin" type="number" min="1" max="100" step="1" data-rare="unidMinItemLevel"></div>
          </div>
          <div class="card">
            <h3>On Hover</h3>
            <div class="row"><div class="rl">Show item value on hover<small>a price chip beside the game tooltip in inventory / stash / vendor / reward UIs</small></div>
              <label class="sw"><input type="checkbox" data-hv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Gear inspection<small>Show item level, sockets and rolled explicit mods on hover (experimental)</small></div>
              <label class="sw"><input type="checkbox" data-hv="showItemInspection"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Highlight threshold<small>emphasize the chip at or above this (stack) value (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-hv="highlightMinEx"></div>
            <div class="row"><div class="rl hint-row">Hovering is explicit intent, so this ignores the ground category toggles &amp; value floors &mdash; any priced item shows. Stacks show the per-unit price and the stack total.</div></div>
          </div>

          <div class="card">
            <h3>Stash &amp; Inventory Value</h3>
            <div class="row"><div class="rl">Enabled<small>estimate the value of visible stash items and backpack contents</small></div>
              <label class="sw"><input type="checkbox" data-sv="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Value on each item</div><label class="sw"><input type="checkbox" data-sv="showSlotLabels"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Totals and top items</div><label class="sw"><input type="checkbox" data-sv="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Include inventory</div><label class="sw"><input type="checkbox" data-sv="includeInventory"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Minimum label value (Ex)</div><input class="numin" type="number" step="0.1" min="0" data-sv="minLabelEx"></div>
            <div class="row"><div class="rl">Highlight threshold (Ex)</div><input class="numin" type="number" step="1" min="0" data-sv="highlightMinEx"></div>
            <div class="row"><div class="rl">Top items</div><input class="numin" type="number" step="1" min="1" max="15" data-sv="topCount"></div>
            <div class="row"><div class="rl hint-row">Totals cover the visible items of the open tab. A partial read is marked in the panel. Click its title to collapse it.</div></div>
          </div>

          <!-- Monolith (expedition) reward overlay — a value/pricing feature, grouped here. -->
          <div class="card">
            <h3>Monolith Rewards <span class="tag">&middot; expedition</span></h3>
            <div class="row"><div class="rl">Enabled<small>Read and price runeshape rewards using the recovered 1.0 rune layout. Unknown anchors produce no predictions.</small></div>
              <label class="sw"><input type="checkbox" data-mono="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Min value to show / auto-path<small>hide the monolith entirely (icon, panel, auto-nav) below this (Ex). 0 = show every monolith</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="minValueEx"></div>
            <div class="row"><div class="rl">Highlight threshold<small>green value tier at or above this (Ex)</small></div>
              <input class="numin" type="number" step="1" min="0" data-mono="highlightMinEx"></div>
            <div class="row"><div class="rl">Hide collected<small>drop monoliths whose reward was already claimed</small></div>
              <label class="sw"><input type="checkbox" data-mono="hideCollected"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show reward panel<small>the in-overlay nearby-monolith reward list</small></div>
              <label class="sw"><input type="checkbox" data-mono="showPanel"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Show map label<small>draw value + top reward at the icon</small></div>
              <label class="sw"><input type="checkbox" data-mono="showMapLabel"><span class="track"></span><span class="knob"></span></label></div>
          </div>

          <!-- Currency Exchange depth panel — value/pricing feature, grouped here. -->
          <div class="card">
            <h3>Currency Exchange <span class="tag">&middot; Kalguur market</span></h3>
            <div class="row"><div class="rl">Enabled<small>show the order-book depth panel when the exchange is open</small></div>
              <label class="sw"><input type="checkbox" data-ce="enabled"><span class="track"></span><span class="knob"></span></label></div>
            <div class="row"><div class="rl">Max rows<small>ladder rows to show per side</small></div>
              <input class="numin" type="number" step="1" min="1" max="64" data-ce="maxRows"></div>
            <div class="row"><div class="rl hint-row">The exchange guide shows I Want per I Have, available stock and an estimated fill for whole lots.</div></div>
          </div>
        </div>
        <div style="margin-top:18px; height:14px"><span class="saved" id="savedMsg2">&#10003; saved to config</span></div>
      </section>

    </main>
  </div>
</div>

<script>
const $ = s => document.querySelector(s);
const $$ = s => [...document.querySelectorAll(s)];
let state=null, zone=null;
// Only these five profiles are exposed. The server never accepts a path.
const cfgHelp={
  markers:'summoningCircle 是召喚法陣，checkpoint 是記錄點。size 控制圖示大小（0.5–40），activeColor / usedColor 控制兩種顏色，keepAfterUse 決定使用後是否保留。rules 按順序比對，第一條命中生效。',
  'stone-score':'继承 waystones.json 的当前方案，按显性词缀数分级。',
  tablets:'先行者碑牌按类型与词缀数量评分，暗金除外。',
  waystones:'yieldOnly 開啟純收益模式，yieldRules 控制權重及顏色。active 從 0 起算。多行文字用 \n 分隔，也可前往「地圖石」編輯個人方案。',
  terrain:'outlinePreset 為 0 自訂、1 深色、2 亮黃、3 跑馬燈。rainbowStepMs 是每色毫秒數（250–10000）。顏色使用 #RRGGBB。',
  hotkeys:'bindings 使用 Windows 虛擬鍵碼，例如 F2 為 113，F12 為 123。不可重複或使用已保留的小鍵盤按鍵。expedition 使用 Numpad5 等按鍵名稱。',
  display:'offX / offY 為像素偏移。scaleMul 為 0.05–5，radarMapOpacity 為 0–1，mapFontSize 為地圖文字大小（8–36）。'
};
/*__CONFIG_NOTES__*/
const cfgSelect=$('#cfgFile'),cfgArea=$('#cfgText'),cfgStatus=$('#cfgState');
let cfgDirty=false,cfgBusy=false,cfgBackup=false,cfgVersion=-1,cfgName=cfgSelect.value;
function cfgMessage(message,bad=false){
  cfgStatus.textContent=message; cfgStatus.classList.toggle('bad',bad);
}
function cfgControls(){
  cfgSelect.disabled=$('#cfgReload').disabled=cfgBusy;
  cfgArea.readOnly=cfgBusy||cfgVersion<0;
  $('#cfgUndo').disabled=cfgBusy||!cfgBackup;
  $('#cfgSave').disabled=$('#cfgCheck').disabled=cfgArea.readOnly;
}
async function cfgRequest(action){
  if(cfgBusy)return;
  if(cfgName==='waystones'&&['save','restore'].includes(action)&&wsDirty&&
     !confirm('地圖石分頁有未儲存的改動，仍要用這裡的設定取代嗎？'))return;
  if(action==='restore'&&!confirm('還原目前檔案？將取代尚未儲存的編輯。'))return;
  if(action==='read'&&cfgDirty&&!confirm('捨棄尚未儲存的編輯？')){cfgSelect.value=cfgName;return;}
  if(action==='read'&&cfgName!==cfgSelect.value){
    cfgName=cfgSelect.value;cfgVersion=-1;cfgArea.value='';cfgBackup=cfgDirty=false;
  }
  $('#cfgHelp').textContent=cfgHelp[cfgName];
  cfgBusy=true;cfgControls();cfgMessage('處理中…');
  try{
    const body={file:cfgName,action,revision:cfgVersion};
    if(action==='save'||action==='validate')body.text=cfgNotes.strip(cfgArea.value);
    const response=await fetch('/api/live-config',{method:'POST',headers:{'Content-Type':'application/json; charset=utf-8','X-Radar-Editor':'1'},body:JSON.stringify(body)});
    const data=await response.json();
    if(!response.ok)throw Error(data.error||'操作失敗');
    if(action==='validate'){cfgMessage('校驗通過，尚未寫入');return;}
    const annotated=cfgNotes.show(cfgName,data.text);
    if(cfgArea.value!==annotated)cfgArea.value=annotated;
    cfgVersion=data.revision;cfgBackup=data.backup;cfgDirty=false;
    mapPreview.refresh();
    if(cfgName==='waystones'&&action!=='read'){wsConfig=null;wsDirty=false;}
    cfgMessage(data.error||({read:'已載入',save:'已儲存並套用',restore:'已還原並套用'})[action],!!data.error);
  }catch(e){cfgMessage(e.message||'讀取失敗',true);}
  finally{cfgBusy=false;cfgControls();}
}
cfgSelect.onchange=$('#cfgReload').onclick=()=>cfgRequest('read');
$('#cfgUndo').onclick=()=>cfgRequest('restore');
$('#cfgCheck').onclick=()=>cfgRequest('validate');
$('#cfgSave').onclick=()=>cfgRequest('save');
cfgArea.oninput=()=>{cfgDirty=true;cfgMessage('尚未儲存');mapPreview.refresh();};
cfgArea.onkeydown=e=>{if(e.ctrlKey&&e.key.toLowerCase()==='s'){e.preventDefault();if(!cfgArea.readOnly)cfgRequest('save');}};
window.addEventListener('beforeunload',e=>{if(cfgDirty){e.preventDefault();e.returnValue='';}});
cfgControls();

let activeTab='filters';
let atlasData=null, atlasView='region', atlasSel=new Set(), atlasHl=null, atlasNav=null, atlasArrow=null, atlasHlSelOnly=false, atlasGroup='all';

/* ── tabs ── */
$$('.tab').forEach(t=>t.onclick=()=>{
  activeTab=t.dataset.tab;
  $$('.tab').forEach(x=>x.classList.toggle('on',x===t));
  $$('.view').forEach(v=>v.hidden = v.dataset.view!==activeTab);
  if(activeTab==='livecfg'){if(!cfgDirty)cfgRequest('read');else mapPreview.refresh();}
  if(activeTab==='settings') loadSettings();
  if(activeTab==='waystones') loadWaystones();
  if(activeTab==='value'){ loadSettings(); pollPrices(); }
  if(activeTab==='filters') loadFilters();
  if(activeTab==='landmarks') loadLandmarks();
  if(activeTab==='atlas'){ if(!atlasData) loadAtlas(); else renderAtlas(); }
  if(activeTab==='expedition') pollExpedition(true);
});

/* ── polling (left rail vitals/zone/census) ── */
async function getJSON(u){ const r=await fetch(u,{cache:'no-store'}); if(!r.ok) throw 0; return r.json(); }
function setConn(live){ $('#conn').classList.toggle('live',live); $('#connTxt').textContent = live?'live':'offline'; }

/*__LOCALIZATION__*/

async function tick(){
  try{
    state = await getJSON('/state');
    setConn(true);
    try{ zone = await getJSON('/api/zone'); }catch(e){ zone=null; }
    renderState();
    if(activeTab==='value') pollPrices();   // keep the league/status live (prices load a few s after launch)
    if(activeTab==='expedition') pollExpedition(false);
    if(activeTab==='settings') pollAutoRadar();
  }catch(e){ setConn(false); }
}

/* ── settings tab (writes radar/visual + flask via the loopback-gated /api/settings) ── */
let upstreamReleasePoll = null;
async function loadUpstreamRelease(){
  if(upstreamReleasePoll){clearTimeout(upstreamReleasePoll);upstreamReleasePoll=null;}
  const card=$('#upstreamReleaseCard');
  try{
    const v=await getJSON('/api/version');
    if(v.updateAvailable && v.latest){
      $('#upstreamReleaseText').textContent=`The original author released ${v.latest}, newer than this custom build ${v.current}.`;
      $('#upstreamReleaseLink').href=v.url;
      $('#upstreamReleaseLink').hidden=false;
      card.hidden=false;
    }else if(v.checkComplete){
      card.hidden=true;
    }else{
      $('#upstreamReleaseText').textContent='Checking the original author’s latest release…';
      $('#upstreamReleaseLink').hidden=true;
      card.hidden=false;
      upstreamReleasePoll=setTimeout(loadUpstreamRelease,750);
    }
  }catch(e){
    if(upstreamReleasePoll){clearTimeout(upstreamReleasePoll);upstreamReleasePoll=null;}
    card.hidden=true;
  }
}
// Waystone editor. Only rule sets are posted. The preview text stays in this page.
function wsTerms(s){
  const seen=new Set();
  return s.split(/\r?\n/).map(t=>t.trim()).filter(t=>{
    const key=t.toLowerCase();
    if(!key || seen.has(key))return false;
    seen.add(key); return true;
  });
}
function wsQueries(profile,all){
  const escape=t=>t.replace(/[.*+?^$(){}|[\]\\]/g,'\\$&');
  const block=wsTerms(profile.block).map(escape), prefer=wsTerms(profile.prefer).map(escape);
  if([...block,...prefer].some(t=>/["!]/.test(t))) return null;
  const safe=block.length?'"!'+block.join('|')+'"':'';
  const wanted=all?prefer.map(t=>'"'+t+'"').join(' '):prefer.length?'"'+prefer.join('|')+'"':'';
  return [safe,wanted?[safe,wanted].filter(Boolean).join(' '):''];
}
let wsConfig=null, wsLoading=false, wsDirty=false;
const wsExample='怪群大小=1\n怪物效能=0.5\n物品稀有度=0.45\n怪物稀有度=0.4\n換界石掉落機率=0.03\n詞綴 異常狀態門檻=-5\n詞綴 時空鎖鏈=-2\n顏色 0=#CBD5E1\n顏色 20=#67C8FF\n顏色 30=#56E69B\n顏色 40=#D594FF\n顏色 50=#FFD454';
function wsScoreCopy(raw,rules){
  if(!rules || !/(換界石|换界石|引路石|地图石|地圖石|waystone)/i.test(raw) ||
      /未鑑定|未鑒定|未鉴定|未辨識|unidentified/i.test(raw))return null;
  const parts=raw.split(/^-{8,}\s*$/m);
  if(parts.length<2)return null;
  const lines=parts.slice(1).join('\n').split(/\r?\n/).map(l=>l.trim()).filter(l=>!/^(\{|Can be used|可用於|可用于)/i.test(l));
  const keys=[['怪群大小','pack size'],['怪物效能','monster effectiveness'],['物品稀有度','item rarity'],['怪物稀有度','monster rarity'],['換界石掉落機率','换界石掉落机率','换界石掉落几率','地图石掉落几率','地圖石掉落機率','waystone drop chance']];
  let sum=0;
  const seen=new Set();
  for(const line of lines){
    const m=line.match(/^[■\s]*([^:：]+)[:：]\s*([+-]?\d{1,4})%/);
    if(!m)continue;
    const i=keys.findIndex(list=>list.includes(m[1].trim().toLowerCase()));
    if(i<0)continue;
    if(seen.has(i))return null;
    seen.add(i);sum+=Number(m[2])*Math.round(rules.weights[i]*1000);
  }
  if(!seen.size)return null;
  for(const [term,n] of Object.entries(rules.adjust))
    if(lines.some(l=>l.toLowerCase().includes(term.toLowerCase())))sum+=Math.round(n*1000);
  const score=Math.min(999,Math.max(0,Math.round(sum/1000)));
  return [score,Object.entries(rules.colors).filter(([min])=>score>=Number(min)).pop()[1]];
}
let wsParsed=null,wsTimer,wsRevision=0;
function wsChip(label,color){
  const span=document.createElement('span');
  span.className='ws-chip';span.textContent=label;span.style.backgroundColor=color;
  const rgb=color.slice(1).match(/../g).map(x=>parseInt(x,16));
  span.style.color=rgb[0]*.299+rgb[1]*.587+rgb[2]*.114>135?'#090909':'white';
  return span;
}
function wsValidate(){
  const id=++wsRevision,body=$('#wsRules').value;
  clearTimeout(wsTimer);wsParsed=null;
  $('#wsBands').replaceChildren();$('#wsError').textContent='';$('#wsScore').replaceChildren();
  if(!body.trim())return;
  wsTimer=setTimeout(async()=>{
    try{
      const r=await fetch('/api/waystone-rules',{method:'POST',body});
      if(!r.ok)throw 0;
      const {rules,error}=await r.json();
      if(id!==wsRevision)return;
      if(error){$('#wsError').textContent=error;return;}
      wsParsed=rules;
      for(const [min,c] of Object.entries(rules.colors))$('#wsBands').append(wsChip(min+' 分起',c));
      wsPreview();
    }catch{if(id===wsRevision)$('#wsError').textContent='無法驗證，請確認雷達正在執行';}
  },240);
}
function wsShow(){
  const s=wsConfig,p=s.profiles[s.active];
  $('#wsYield').checked=s.yieldOnly;
  for(const id of ['wsKeywords','wsSearch','wsLegacy','wsCustomHelp','wsCustomNote','wsPick','wsName','wsNew','wsDelete'])
    $('#'+id).style.display=s.yieldOnly?'none':'';
  for(const id of ['wsYieldInfo','wsReason'])$('#'+id).hidden=!s.yieldOnly;
  $('#wsRules').readOnly=s.yieldOnly;
  $('#wsRules').value=s.yieldOnly?wsYieldText:p.rules||'';wsValidate();
  $('#wsOn').checked=s.enabled;
  $('#wsBatch').checked=s.batch;
  $('#wsPick').replaceChildren(...s.profiles.map((v,i)=>new Option(v.name,String(i))));
  $('#wsPick').value=String(s.active);
  $('#wsNew').disabled=s.profiles.length>=24;
  $('#wsDelete').disabled=s.profiles.length<=1;
  for(const k of ['Name','Block','Warn','Prefer']) $('#ws'+k).value=p[k.toLowerCase()];
  wsPreview();
}
function wsPreview(){
  const p=wsConfig.profiles[wsConfig.active], queries=wsQueries(p,$('#wsAll').checked);
  for(const [i,id] of ['wsSafe','wsGood'].entries()){
    const v=queries?.[i]||'';
    $('#'+id).value=v;
    $('#'+id+'N').textContent=v.length+' 字';
    $('[data-wscopy="'+id+'"]').disabled=!v;
  }
  $('#wsHint').textContent=!queries?'搜尋詞請勿使用雙引號或驚嘆號。':queries.some(s=>s.length>50)?'搜尋式較長，請確認遊戲沒有截斷。':'';
  const out=$('#wsScore'),sample=$('#wsPaste').value;
  out.replaceChildren();
  if(wsParsed&&sample.trim()){
    const result=wsScoreCopy(sample,wsParsed);
    if(result)out.append(wsChip(result[0]+' 分',result[1]));
    else out.textContent='無法評分，請貼上完整已鑑定換界石';
  }
  if(wsConfig.yieldOnly){$('#wsPreview').textContent='';return;}
  const raw=$('#wsPaste').value.toLowerCase().split(/[\r\n]+/);
  const text=raw.slice(Math.max(0,raw.findIndex(l=>l.startsWith('--------'))+1))
    .map(l=>l.trim()).filter(l=>!/^(\{|Can be used|可用於|可用于)/i.test(l));
  $('#wsPreview').textContent=!$('#wsPaste').value.trim()?'':text.some(l=>/^(unidentified|未鑑定|未鑒定|未鉴定|未辨識)$/.test(l))?'未鑑定':
    [['避開',p.block],['注意',p.warn],['偏好',p.prefer]].map(([label,s])=>{
      const hits=wsTerms(s).filter(t=>text.some(l=>l.includes(t.toLowerCase())));
      return label+' · '+(hits.join('、')||'—');
    }).join('　');
}
let wsYieldText;
async function loadWaystones(){
  if((wsConfig&&wsDirty)||wsLoading)return;
  wsLoading=true;
  try{
    const saved=await getJSON('/api/settings');
    wsYieldText=saved.waystoneYield;
    wsConfig=saved.waystones;
    wsShow();
    wsDirty=false;
    const dirty=()=>{wsDirty=true;$('#wsMsg').textContent='尚未儲存';};
    $('#wsRules').oninput=e=>{wsConfig.profiles[wsConfig.active].rules=e.target.value;wsValidate();dirty();};
    $('#wsExample').onclick=()=>{
      const field=$('#wsRules');
      if(field.value.trim()&&!confirm('以黑武僧範例取代目前的評分文字？'))return;
      field.value=wsExample;field.dispatchEvent(new Event('input'));
    };
    $('#wsYield').onchange=e=>{wsConfig.yieldOnly=e.target.checked;wsShow();dirty();};
    $('#wsBatch').onchange=e=>{wsConfig.batch=e.target.checked;dirty();};
    $('#wsOn').onchange=e=>{wsConfig.enabled=e.target.checked;dirty();};
    $('#wsPick').onchange=e=>{wsConfig.active=+e.target.value;wsShow();dirty();};
    for(const k of ['Name','Block','Warn','Prefer']) $('#ws'+k).oninput=e=>{
      wsConfig.profiles[wsConfig.active][k.toLowerCase()]=e.target.value;
      if(k==='Name')$('#wsPick').selectedOptions[0].text=e.target.value;
      wsPreview();dirty();
    };
    $('#wsNew').onclick=()=>{
      const profile=wsConfig.profiles[wsConfig.active];
      wsConfig.profiles.push({...profile,name:profile.name.slice(0,27)+' 副本'});
      wsConfig.active=wsConfig.profiles.length-1;wsShow();dirty();
    };
    $('#wsDelete').onclick=()=>{
      if(wsConfig.profiles.length<2||!confirm('刪除目前方案？'))return;
      wsConfig.profiles.splice(wsConfig.active,1);
      wsConfig.active=Math.max(0,wsConfig.active-1);wsShow();dirty();
    };
    $('#wsSave').onclick=async()=>{
      const bad=wsConfig.profiles.findIndex(p=>!p.name.trim()||[p.block,p.warn,p.prefer].some(s=>wsTerms(s).some(t=>t.length>64||/[\x00-\x1f]/.test(t))));
      if(bad>=0){$('#wsMsg').textContent='請檢查方案 '+(bad+1)+' 名稱及關鍵字（每行最多 64 字）';return;}
      const before=JSON.stringify(wsConfig);
      for(const [i,p] of wsConfig.profiles.entries()){
        if(!p.rules?.trim())continue;
        try{
          const r=await fetch('/api/waystone-rules',{method:'POST',body:p.rules});
          if(!r.ok)throw 0;
          const {error}=await r.json();
          if(error){$('#wsMsg').textContent=p.name+' · '+error;return;}
        }catch{$('#wsMsg').textContent='無法驗證方案';return;}
      }
      if(before!==JSON.stringify(wsConfig))return;
      $('#wsSave').disabled=true;
      const result=await saveSetting('waystones',wsConfig);
      $('#wsSave').disabled=false;
      if(before===JSON.stringify(wsConfig)){
        wsDirty=!result?.applied?.includes('waystones');
        $('#wsMsg').textContent=wsDirty?'儲存失敗，請重試':'已儲存並套用';
      }
    };
    $('#wsPaste').oninput=wsPreview; $('#wsAll').onchange=wsPreview;
    $$('[data-wscopy]').forEach(btn=>btn.onclick=async()=>{
      const field=$('#'+btn.dataset.wscopy);field.select();
      try{await navigator.clipboard.writeText(field.value);btn.textContent='已複製';}
      catch{btn.textContent='按 Ctrl+C';}
      setTimeout(()=>btn.textContent='複製',1500);
    });
  }catch{wsConfig=null;$('#wsMsg').textContent='載入失敗，請重新開啟此頁';}
  finally{wsLoading=false;}
}
// End waystone editor
async function loadSettings(){
  loadUpstreamRelease();
  await terrainQueue;
  try{
    const s = await getJSON('/api/settings');
    $$('[data-set]').forEach(el=>{
      const k=el.dataset.set;
      if(el.type==='checkbox') el.checked=!!s[k];
      else if(el.classList.contains('hotkeyin')) { el.value=vkToHotkey(s[k]); el.dataset.savedValue=s[k]; }
      else if(el.classList.contains('opacityin')) { el.value=Math.round((s[k]??1)*100); $('#radarOpacityValue').textContent=el.value+'%'; }
      else if(el.classList.contains('keyin')) { el.value=vkToChar(s[k]); el.dataset.savedValue=s[k]; }
      else if(s[k]!==undefined) el.value=s[k];
    });
    hpBars = s.hpBars || null;
    terrain = s.terrain || null;
    renderPalette(s.rainbowDefaults, s.rainbowMaxColors);
    gi = s.groundItems || {};
    hover = s.hoverPrice || {};
    sv = s.stashValue || {};
    mono = s.monoliths || {};
    ce = s.currencyExchange || {};
    ih = s.itemHighlight || null;
    rare = s.rareScoring || null;
    renderAutoRadar(s.autoRadar);
    renderHpBars(); renderTerrain(); renderGround(); renderHover(); renderStashValue(); renderMono(); renderExchange(); renderItemHighlights(); renderRareScoring();
  }catch(e){}
}

let autoRadarSave=Promise.resolve(), autoRadarPending=0, autoRadarPollAt=0;
function pollAutoRadar(){
  if(autoRadarPending||Date.now()<autoRadarPollAt) return;
  autoRadarPollAt=Date.now()+2000;
  getJSON('/api/settings').then(s=>renderAutoRadar(s.autoRadar)).catch(()=>{});
}
function renderAutoRadar(settings){
  if(!settings||autoRadarPending) return;
  $$('[data-ar]').forEach(el=>{
    const key=el.dataset.ar;
    el.checked=!!settings[key];
    el.onchange=()=>{
      const value=el.checked;
      autoRadarPending++;
      autoRadarSave=autoRadarSave.then(()=>saveSetting('autoRadar',{[key]:value})).finally(()=>autoRadarPending--);
    };
  });
}

/* ── ground-item pricing (nested object: POST the whole {groundItems}) ── */
let gi = null;
function renderGround(){
  if(!gi) return;
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.checked=!!gi[k];
    else if(gi[k]!==undefined && gi[k]!==null) el.value=gi[k];
  });
  const cats=new Set((gi.categories||[]).map(c=>(c||'').toLowerCase()));
  $$('#giCats .chip').forEach(c=>c.classList.toggle('on', cats.has(c.dataset.gicat.toLowerCase())));
}
function saveGround(){ if(gi) saveSetting('groundItems', gi); }
function wireGround(){
  $$('[data-gi]').forEach(el=>{
    const k=el.dataset.gi;
    if(el.type==='checkbox') el.onchange=()=>{ gi=gi||{}; gi[k]=el.checked; saveGround(); };
    else if(el.type==='text') el.onchange=()=>{ gi=gi||{}; gi[k]=el.value.trim(); saveGround(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ gi=gi||{}; gi[k]=v; saveGround(); } };
  });
  $$('#giCats .chip').forEach(c=>c.onclick=()=>{
    c.classList.toggle('on');
    gi=gi||{};
    gi.categories=$$('#giCats .chip.on').map(x=>x.dataset.gicat);
    saveGround();
  });
}
/* ── hover price chip (nested object: POST the whole {hoverPrice}) ── */
let ih=null;
let rare=null;
function renderRareScoring(){
  if(!rare) return;
  $$('[data-rare]').forEach(el=>{
    const k=el.dataset.rare;
    if(el.type==='checkbox') el.checked=!!rare[k]; else el.value=rare[k];
    el.onchange=()=>{rare[k]=el.type==='checkbox'?el.checked:parseFloat(el.value)||1;saveSetting('rareScoring',rare);};
  });
}
function saveItemHighlights(){ if(ih) saveSetting('itemHighlight',ih); }
function renderItemHighlights(){
  if(!ih) return;
  $$('[data-ih]').forEach(el=>{el.checked=!!ih[el.dataset.ih];el.onchange=()=>{ih[el.dataset.ih]=el.checked;saveItemHighlights();};});
  const list=$('#ihRules'); if(!list) return;
  list.innerHTML=(ih.rules||[]).map((r,i)=>`<div class="mechrow" data-i="${i}">
    <div class="top"><label class="sw"><input type="checkbox" data-ihr="enabled"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" data-ihr="name" value="${esc(r.name)}" aria-label="Rule name"><input type="color" data-ihr="color" value="${esc(r.color)}"><button type="button" class="chip ih-delete">×</button></div>
    <div class="row"><div class="rl">Panel / badge</div><select data-ihr="scope">${['Both','Npc','Stash'].map(s=>`<option${r.scope===s?' selected':''}>${s}</option>`).join('')}</select><input class="mname" data-ihr="badge" value="${esc(r.badge)}" aria-label="Badge"></div>
    <input class="matchin" data-ihr="itemTypes" value="${esc((r.itemTypes||[]).join(', '))}" placeholder="Item types, comma-separated (any if blank)">
    <input class="matchin" data-ihr="rarities" value="${esc((r.rarities||[]).join(', '))}" placeholder="Rarities (Normal, Magic, Rare, Unique)">
    <input class="matchin" data-ihr="modClauses" value="${esc((r.modClauses||[]).join(', '))}" placeholder="Mods: Life>=25+Resistance>=10, Spirit>=10">
    <div class="row"><div class="rl">Minimum sockets</div><input class="numin" type="number" min="0" max="6" data-ihr="minSockets" value="${r.minSockets||0}"></div>
    </div>`).join('');
  $$('#ihRules .mechrow').forEach(row=>{
    const r=ih.rules[+row.dataset.i];
    row.querySelectorAll('[data-ihr]').forEach(el=>el.onchange=()=>{
      const k=el.dataset.ihr;
      if(el.type==='checkbox') r[k]=el.checked;
      else if(el.type==='number') r[k]=Math.max(0,Math.min(6,parseInt(el.value,10)||0));
      else if(['itemTypes','rarities','modClauses'].includes(k)) r[k]=el.value.split(',').map(s=>s.trim()).filter(Boolean);
      else r[k]=el.value;
      saveItemHighlights();
    });
    row.querySelector('.ih-delete').onclick=()=>{ih.rules.splice(+row.dataset.i,1);renderItemHighlights();saveItemHighlights();};
  });
  $('#ihAdd').onclick=()=>{
    ih.rules=ih.rules||[]; if(ih.rules.length>=32) return;
    ih.rules.push({id:'rule-'+Date.now(),name:'New rule',badge:'Item',scope:'Both',enabled:true,color:'#ffd926',itemTypes:[],rarities:[],modClauses:[],minSockets:0});
    renderItemHighlights();saveItemHighlights();
  };
}
let hover = null;
function renderHover(){
  if(!hover) return;
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.checked=!!hover[k];
    else if(hover[k]!==undefined && hover[k]!==null) el.value=hover[k];
  });
}
function saveHover(){ if(hover) saveSetting('hoverPrice', hover); }
function wireHover(){
  $$('[data-hv]').forEach(el=>{
    const k=el.dataset.hv;
    if(el.type==='checkbox') el.onchange=()=>{ hover=hover||{}; hover[k]=el.checked; saveHover(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ hover=hover||{}; hover[k]=v; saveHover(); } };
  });
}
let sv = null;
function renderStashValue(){
  if(!sv) return;
  $$('[data-sv]').forEach(el=>{
    const key=el.dataset.sv;
    if(el.type==='checkbox') el.checked=!!sv[key];
    else if(sv[key]!==undefined) el.value=sv[key];
  });
}
function wireStashValue(){
  $$('[data-sv]').forEach(el=>el.addEventListener('change',()=>{
    if(!sv)return;
    const value=el.type==='checkbox'?el.checked:Number(el.value);
    if(el.type!=='checkbox'&&!Number.isFinite(value))return;
    sv[el.dataset.sv]=value;
    saveSetting('stashValue',sv);
  }));
}
/* ── live pricing status: shows the resolved league + load state, and uses the detected league as the
      placeholder in the (blank = auto-detect) league field so the user can see what auto-detect picked. ── */
async function pollPrices(){
  try{
    const p = await getJSON('/api/prices');
    const st = $('#priceStatus'); const lg = $('#giLeague');
    if(lg && p.league) lg.placeholder = p.league + ' (auto)';
    if(st){
      st.textContent = p.loaded
        ? `${p.league||'?'} — ${p.count||0} items loaded`
        : (p.status||'loading…');
      st.style.color = p.loaded ? 'var(--good, #3ddc97)' : 'var(--ink-dim)';
    }
  }catch(e){}
}
/* ── monolith (expedition) rewards (nested object: POST the whole {monoliths}) ── */
let mono = null;
function renderMono(){
  if(!mono) return;
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.checked=!!mono[k];
    else if(mono[k]!==undefined && mono[k]!==null) el.value=mono[k];
  });
}
function saveMono(){ if(mono) saveSetting('monoliths', mono); }
function wireMono(){
  $$('[data-mono]').forEach(el=>{
    const k=el.dataset.mono;
    if(el.type==='checkbox') el.onchange=()=>{ mono=mono||{}; mono[k]=el.checked; saveMono(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ mono=mono||{}; mono[k]=v; saveMono(); } };
  });
}
/* ── currency exchange depth panel (nested object: POST the whole {currencyExchange}) ── */
let ce = null;
function renderExchange(){
  if(!ce) return;
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.checked=!!ce[k];
    else if(ce[k]!==undefined && ce[k]!==null) el.value=ce[k];
  });
}
function saveExchange(){ if(ce) saveSetting('currencyExchange', ce); }
function wireExchange(){
  $$('[data-ce]').forEach(el=>{
    const k=el.dataset.ce;
    if(el.type==='checkbox') el.onchange=()=>{ ce=ce||{}; ce[k]=el.checked; saveExchange(); };
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)){ ce=ce||{}; ce[k]=v; saveExchange(); } };
  });
}
async function saveSetting(key,val){
  try{
    const r=await fetch('/api/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({[key]:val})});
    if(!r.ok) throw new Error('save failed');
    const result=await r.json();
    if(HOTKEY_SETTING_KEYS.has(key) && !result.applied?.includes(key)){
      showHotkeyStatus('That key is already assigned to another action. The previous key is kept.');
      return result;
    }
    if(HOTKEY_SETTING_KEYS.has(key)) showHotkeyStatus('');
    // Flash every on-page "saved" indicator (one per tab) — only the visible tab's is seen.
    $$('.saved').forEach(m=>{ m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); });
    return result;
  }catch(e){
    if(HOTKEY_SETTING_KEYS.has(key)) showHotkeyStatus('Could not save this key. The previous assignment is kept.');
    return null;
  }
}
const HOTKEY_SETTING_KEYS=new Set(Array.from(document.querySelectorAll('.hotkeyin,.keyin'), el=>el.dataset.set));
function showHotkeyStatus(message){
  const el=$('#hotkeyStatus'); if(!el) return;
  el.textContent=message; el.hidden=!message;
}
function wireSettings(){
  $$('[data-set]').forEach(el=>{
    const k=el.dataset.set;
    if(el.type==='checkbox') el.onchange=()=>saveSetting(k,el.checked);
    else if(el.classList.contains('opacityin')) { el.oninput=()=>$('#radarOpacityValue').textContent=el.value+'%'; el.onchange=()=>saveSetting(k,Number(el.value)/100); }
    else if(HOTKEY_SETTING_KEYS.has(k)) el.onchange=async()=>{
      const flask=el.classList.contains('keyin'), format=flask?vkToChar:vkToHotkey;
      const vk=flask?charToVk(el.value):hotkeyToVk(el.value);
      if(!vk){
        el.value=format(Number(el.dataset.savedValue));
        showHotkeyStatus(flask?'Enter a single letter or number for the flask key.':'Enter F1–F12, A–Z, or 0–9.');
        return;
      }
      el.disabled=true;
      const result=await saveSetting(k,vk), saved=result?.settings?.[k];
      if(Number.isInteger(saved)) el.dataset.savedValue=saved;
      el.value=format(Number(el.dataset.savedValue));
      el.disabled=false;
    };
    else if(el.tagName==='SELECT') el.onchange=()=>saveSetting(k,el.value); // string value (e.g. flask mode)
    else el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)) saveSetting(k,v); };
  });
}
// Flask key inputs accept a single character ('1'-'9', letters) → Win32 VK (== ASCII of uppercase).
const charToVk = s => { const c=(s||'').trim().toUpperCase().charCodeAt(0); return isNaN(c)?0:c; };
const vkToChar = v => v ? String.fromCharCode(v) : '';
const hotkeyToVk = s => { const t=(s||'').trim().toUpperCase(); const f=t.match(/^F([1-9]|1[0-2])$/); if(f) return 0x70+Number(f[1])-1; return t.length===1 && /^[A-Z0-9]$/.test(t) ? t.charCodeAt(0) : 0; };
const vkToHotkey = v => v>=0x70&&v<=0x7B ? 'F'+(v-0x70+1) : vkToChar(v);

/* ── icon / HP-bar / mechanics editors (nested objects: POST the whole {styles}/{hpBars}) ── */
let styles=null, hpBars=null, terrain=null;
const ICON_KEYS=[
  ['monsterNormal','Monster · Normal'],['monsterMagic','Monster · Magic'],
  ['monsterRare','Monster · Rare'],['monsterUnique','Monster · Unique'],
  ['player','Player'],['npc','NPC'],['chestRare','Chest · Rare'],
  ['chestUnique','Chest · Unique'],['chestMagic','Chest · Magic'],['chestNormal','Chest · Normal'],['transition','Transition'],
  ['poi','Point of Interest'],['landmark','Landmark']];
const esc=s=>(s||'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const pct=o=>Math.round((o==null?1:o)*100);

/* ── SVG icon library (served by /api/icons): drives both the in-page previews and the picker grid. ── */
let ICONS=[], iconVersion=-1, loadingIcons=false;
const ICONMAP=Object.create(null);
async function loadIcons(){
  if(loadingIcons)return;
  loadingIcons=true;
  try{
    const data=await getJSON('/api/icons?since='+iconVersion);
    if(!data)return;
    ICONS=data.icons;
    for(const k in ICONMAP)delete ICONMAP[k];
    ICONS.forEach(d=>ICONMAP[d.name.toLowerCase()]=d);
    document.querySelectorAll('svg[data-radar-icon]').forEach(svg=>{
      svg.outerHTML=iconSvg(svg.dataset.radarIcon);
    });
    if(_iconPop?.classList.contains('open')&&_refreshPop)_refreshPop();
    mapPreview.reloadIcons();
    iconVersion=data.version;
  }catch{ /* Keep the last library during reconnect. */ }
  finally{loadingIcons=false;}
}
setInterval(()=>{if(!document.hidden)loadIcons();},1200);
const iconDef=name=>ICONMAP[(name||'').toLowerCase()]||null;
function iconSvg(name,color){
  const d=iconDef(name)||iconDef('Circle'); if(!d) return '';
  const c=color||'currentColor';
  return `<svg data-radar-icon="${esc(name||'Circle')}" viewBox="${d.viewBox}" preserveAspectRatio="xMidYMid meet">`
    + (d.paths||[]).map(p=>`<path d="${esc(p)}" fill="${c}"/>`).join('') + `</svg>`;
}
function pickerHtml(name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  return `<span class="iconpick" data-val="${esc(nm)}"><span class="ipreview" style="color:${color||'var(--ink)'}">`
    + iconSvg(nm,color) + `</span><span class="ipname">${esc(nm)}</span><span class="ipcar">▼</span></span>`;
}
function refreshPicker(pk,name,color){
  const d=iconDef(name), nm=d?d.name:(name||'Circle');
  pk.dataset.val=nm;
  const pv=pk.querySelector('.ipreview'); pv.style.color=color||'var(--ink)'; pv.innerHTML=iconSvg(nm,color);
  pk.querySelector('.ipname').textContent=nm;
}
let _iconPop=null,_refreshPop=null;
function ensureIconPop(){
  if(_iconPop) return _iconPop;
  _iconPop=document.createElement('div'); _iconPop.id='iconPop'; document.body.appendChild(_iconPop);
  document.addEventListener('mousedown',e=>{
    if(_iconPop.classList.contains('open') && !_iconPop.contains(e.target) && !e.target.closest('.iconpick')) _iconPop.classList.remove('open');
  });
  return _iconPop;
}
function openIconPicker(anchor,current,cb){
  _refreshPop=()=>openIconPicker(anchor,current,cb);
  const pop=ensureIconPop();
  pop.innerHTML='<div class="ipop-grid">'+ICONS.map(d=>
    `<div class="ipop-cell${d.name.toLowerCase()===(current||'').toLowerCase()?' sel':''}" data-n="${esc(d.name)}" title="${esc(d.name)}">`
    + iconSvg(d.name) + `<span class="cn">${esc(d.name)}</span></div>`).join('')+'</div>';
  pop.querySelectorAll('.ipop-cell').forEach(c=>c.onclick=()=>{ pop.classList.remove('open'); cb(c.dataset.n); });
  pop.classList.add('open');
  const r=anchor.getBoundingClientRect(), pw=pop.offsetWidth, ph=pop.offsetHeight;
  let left=Math.min(r.left, innerWidth-8-pw), top=r.bottom+4;
  if(top+ph>innerHeight-8) top=Math.max(8, r.top-4-ph);
  pop.style.left=Math.max(8,left)+'px'; pop.style.top=top+'px';
}
const saveStyles=()=>{ if(styles) saveSetting('styles',styles); };
const saveHpBars=()=>{ if(hpBars) saveSetting('hpBars',hpBars); };

function renderHpBars(){
  if(!hpBars) return;
  $$('[data-hp]').forEach(el=>{ if(hpBars[el.dataset.hp]!==undefined) el.value=hpBars[el.dataset.hp]; });
  $$('[data-hpcolor]').forEach(el=>{ el.value=hpBars[el.dataset.hpcolor]||'#ffffff'; });
}
function wireHpBars(){
  $$('[data-hp]').forEach(el=>{ el.onchange=()=>{ const v=parseFloat(el.value); if(!isNaN(v)&&hpBars){ hpBars[el.dataset.hp]=v; saveHpBars(); } }; });
  $$('[data-hpcolor]').forEach(el=>{ el.onchange=()=>{ if(hpBars){ hpBars[el.dataset.hpcolor]=el.value; saveHpBars(); } }; });
}

/* ── terrain color/transparency (POSTs the whole {terrain} object; rebuilds the terrain bitmap) ── */
// Rainbow editor. Hue increases clockwise from red at the top. Radius is saturation.
function rainbowHex(h,s,v){
  const component=n=>{
    const k=(n+h/60)%6;
    return Math.round(255*v*(1-s*Math.max(0,Math.min(k,4-k,1)))).toString(16).padStart(2,'0');
  };
  return ('#'+component(5)+component(3)+component(1)).toUpperCase();
}
function rainbowHsv(hex){
  const [r,g,b]=hex.slice(1).match(/../g).map(c=>parseInt(c,16)/255);
  const v=Math.max(r,g,b), d=v-Math.min(r,g,b);
  const h=d===0?0:v===r?(g-b)/d:v===g?2+(b-r)/d:4+(r-g)/d;
  return {h:(h*60+360)%360,s:v?d/v:0,v};
}
function rainbowPoint(x,y,hue){
  const radius=Math.hypot(x,y);
  return {h:radius?(Math.atan2(x,-y)*180/Math.PI+360)%360:hue,s:Math.min(1,radius)};
}
let terrainQueue=Promise.resolve();
function saveTerrain(){
  if(!terrain) return;
  const copy={...terrain,rainbowColors:terrain.rainbowColors.slice()};
  terrainQueue=terrainQueue.then(async()=>{
    const result=await saveSetting('terrain',copy);
    $('#rbFailure').hidden=!!result?.applied?.includes('terrain');
  });
}
function renderPalette(defaults,limit){
  const editor=$('#rbEditor');
  editor.hidden=!terrain || !terrain.rainbowColors?.length;
  if(editor.hidden) return;
  const colors=terrain.rainbowColors, wheel=$('#rbWheel'), swatches=$('#rbColors');
  const hex=$('#rbHex'), value=$('#rbValue'), pointer=$('#rbPointer');
  const add=$('#rbAdd'), remove=$('#rbRemove');
  let index=0, hsv;
  function paint(){
    const color=colors[index], angle=hsv.h*Math.PI/180;
    const chip=swatches.children[index];
    chip.style.setProperty('--swatch',color);
    chip.title=color;
    chip.setAttribute('aria-label',(index+1)+' · '+color);
    $('#rbSample').style.setProperty('--sample',color);
    hex.value=color;
    value.value=Math.round(hsv.v*100);
    $('#rbPercent').textContent=value.value+'%';
    wheel.style.setProperty('--shade',1-hsv.v);
    wheel.setAttribute('aria-valuenow',Math.round(hsv.h));
    wheel.setAttribute('aria-valuetext',Math.round(hsv.h)+'° · '+Math.round(hsv.s*100)+'%');
    pointer.style.left=(50+50*hsv.s*Math.sin(angle))+'%';
    pointer.style.top=(50-50*hsv.s*Math.cos(angle))+'%';
  }
  function select(i){
    index=i;
    [...swatches.children].forEach((chip,n)=>chip.setAttribute('aria-pressed',String(n===i)));
    hsv=rainbowHsv(colors[i]);
    paint();
  }
  function rebuild(i){
    swatches.replaceChildren(...colors.map((_,n)=>{
      const chip=document.createElement('button');
      chip.type='button';
      chip.onclick=()=>select(n);
      return chip;
    }));
    add.disabled=colors.length>=limit;
    remove.disabled=colors.length===1;
    $('#rbCount').textContent=colors.length+' / '+limit;
    select(i);
  }
  function update(){
    colors[index]=rainbowHex(hsv.h,hsv.s,hsv.v);
    paint();
  }
  function drag(e){
    const r=wheel.getBoundingClientRect();
    Object.assign(hsv,rainbowPoint(2*(e.clientX-r.left)/r.width-1,2*(e.clientY-r.top)/r.height-1,hsv.h));
    update();
  }
  wheel.onpointerdown=e=>{
    if(e.button!==0 || !e.isPrimary) return;
    wheel.setPointerCapture(e.pointerId);
    drag(e);
  };
  wheel.onpointermove=e=>{ if(wheel.hasPointerCapture(e.pointerId)) drag(e); };
  wheel.onlostpointercapture=()=>saveTerrain();
  wheel.onkeydown=e=>{
    const step=e.shiftKey?10:1;
    if(e.key==='ArrowRight' || e.key==='ArrowLeft') hsv.h=(hsv.h+(e.key==='ArrowRight'?step:-step)+360)%360;
    else if(e.key==='ArrowUp' || e.key==='ArrowDown') hsv.s=Math.max(0,Math.min(1,hsv.s+(e.key==='ArrowUp'?step:-step)/100));
    else return;
    e.preventDefault();
    update();
    saveTerrain();
  };
  value.oninput=()=>{ hsv.v=value.value/100;update(); };
  value.onchange=saveTerrain;
  hex.onchange=()=>{
    const text=hex.value.trim().replace(/^#/,'');
    if(!/^[a-f0-9]{6}$/i.test(text)){ hex.value=colors[index];return; }
    colors[index]='#'+text.toUpperCase();
    select(index);
    saveTerrain();
  };
  hex.onkeydown=e=>{ if(e.key==='Enter') hex.blur(); };
  add.onclick=()=>{
    if(colors.length>=limit) return;
    colors.push(rainbowHex((hsv.h+137.5)%360,0.7,1));
    rebuild(colors.length-1);
    saveTerrain();
  };
  remove.onclick=()=>{
    if(colors.length<=1) return;
    colors.splice(index,1);
    rebuild(Math.min(index,colors.length-1));
    saveTerrain();
  };
  $('#rbReset').onclick=()=>{
    colors.splice(0,colors.length,...defaults);
    rebuild(0);
    saveTerrain();
  };
  rebuild(0);
}
function renderTerrain(){
  if(!terrain) return;
  $$('[data-tcolor]').forEach(el=>{ el.value=terrain[el.dataset.tcolor]||'#ffffff'; });
  $$('[data-topacity]').forEach(el=>{ el.value=Math.round((terrain[el.dataset.topacity]??1)*100); });
  $$('[data-topv]').forEach(el=>{ el.textContent=Math.round((terrain[el.dataset.topv]??1)*100)+'%'; });
}
function wireTerrain(){
  $$('[data-tcolor]').forEach(el=>{ el.onchange=()=>{ if(terrain){ terrain[el.dataset.tcolor]=el.value; saveTerrain(); } }; });
  $$('[data-topacity]').forEach(el=>{
    const k=el.dataset.topacity, v=$(`[data-topv="${k}"]`);
    el.oninput=()=>{ if(v) v.textContent=el.value+'%'; };
    el.onchange=()=>{ if(terrain){ terrain[k]=(+el.value)/100; saveTerrain(); } };
  });
}

function iconRow(key,label,o){
  return `<div class="stylerow" data-k="${key}">
    <label class="sw"><input type="checkbox" class="i-en"${o.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
    <span class="nm">${label}</span>
    ${pickerHtml(o.shape,o.color)}
    <input type="color" class="i-color" value="${o.color||'#ffffff'}">
    <input type="range" class="op i-op" min="0" max="100" value="${pct(o.opacity)}">
    <span class="opv">${pct(o.opacity)}%</span>
    <input type="number" class="numin sz i-size" step="0.1" min="0.5" value="${o.size}">
  </div>`;
}
function renderIcons(){
  if(!styles){ $('#iconStyles').innerHTML=''; return; }
  $('#iconStyles').innerHTML=ICON_KEYS.map(([k,l])=>iconRow(k,l,styles[k]||{})).join('');
  $$('#iconStyles .stylerow').forEach(row=>{
    const o=styles[row.dataset.k]; if(!o) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.i-en').onchange=e=>{ o.enabled=e.target.checked; saveStyles(); };
    pk.onclick=()=>openIconPicker(pk,o.shape,n=>{ o.shape=n; refreshPicker(pk,n,o.color); saveStyles(); });
    row.querySelector('.i-color').onchange=e=>{ o.color=e.target.value; refreshPicker(pk,o.shape,o.color); saveStyles(); };
    const op=row.querySelector('.i-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ o.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.i-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ o.size=v; saveStyles(); } };
  });
}

/* Entity categories a mechanic rule can be gated to (value = Poe2Live.EntityCategory name). Empty
   selection = applies to every category. Labels are friendlier than the raw enum names. */
const MECH_CATS=[['Monster','Monsters'],['Chest','Chests'],['Other','Misc / POI'],
  ['Object','Terrain'],['Npc','NPCs'],['Transition','Transitions']];
function mechRow(m,i){
  const cats=m.categories||[];
  return `<div class="mechrow" data-i="${i}">
    <div class="top">
      <label class="sw"><input type="checkbox" class="m-en"${m.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <input class="mname" placeholder="Name (e.g. Expedition)" value="${esc(m.name)}">
      <button class="delbtn m-del">Remove</button>
    </div>
    <input class="matchin m-match" placeholder="match terms, comma-separated (e.g. Strongbox, StrongBoxes)" value="${esc((m.match||[]).join(', '))}">
    <div class="mcats"><span class="mcats-lbl">Applies to</span>${MECH_CATS.map(([v,l])=>
      `<label class="catchip${cats.includes(v)?' on':''}"><input type="checkbox" class="m-cat" data-cat="${v}"${cats.includes(v)?' checked':''}>${l}</label>`).join('')}
      <span class="mcats-hint">${cats.length?'':'all types'}</span></div>
    <div class="ctl">
      ${pickerHtml(m.shape,m.color)}
      <input type="color" class="m-color" value="${m.color||'#ffffff'}">
      <input type="range" class="op m-op" min="0" max="100" value="${pct(m.opacity)}">
      <span class="opv">${pct(m.opacity)}%</span>
      <input type="number" class="numin sz m-size" step="0.1" min="0.5" value="${m.size}">
    </div>
  </div>`;
}
function renderMechanics(){
  if(!styles){ $('#mechList').innerHTML=''; return; }
  styles.mechanics=styles.mechanics||[];
  $('#mechList').innerHTML=styles.mechanics.map((m,i)=>mechRow(m,i)).join('');
  $$('#mechList .mechrow').forEach(row=>{
    const m=styles.mechanics[+row.dataset.i]; if(!m) return;
    const pk=row.querySelector('.iconpick');
    row.querySelector('.m-en').onchange=e=>{ m.enabled=e.target.checked; saveStyles(); };
    row.querySelector('.mname').onchange=e=>{ m.name=e.target.value; saveStyles(); };
    row.querySelector('.m-match').onchange=e=>{ m.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); saveStyles(); };
    row.querySelectorAll('.m-cat').forEach(cb=>{ cb.onchange=()=>{
      m.categories=[...row.querySelectorAll('.m-cat:checked')].map(c=>c.dataset.cat);
      cb.closest('.catchip').classList.toggle('on',cb.checked);
      const h=row.querySelector('.mcats-hint'); if(h) h.textContent=m.categories.length?'':'all types';
      saveStyles(); }; });
    pk.onclick=()=>openIconPicker(pk,m.shape,n=>{ m.shape=n; refreshPicker(pk,n,m.color); saveStyles(); });
    row.querySelector('.m-color').onchange=e=>{ m.color=e.target.value; refreshPicker(pk,m.shape,m.color); saveStyles(); };
    const op=row.querySelector('.m-op'), opv=row.querySelector('.opv');
    op.oninput=()=>{ opv.textContent=op.value+'%'; };
    op.onchange=()=>{ m.opacity=(+op.value)/100; saveStyles(); };
    row.querySelector('.m-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ m.size=v; saveStyles(); } };
    row.querySelector('.m-del').onclick=()=>{ styles.mechanics.splice(+row.dataset.i,1); renderMechanics(); saveStyles(); };
  });
}
/* ── Rules tab: unified Display Rules + Hidden cull patterns ── */
let hidden=[], drules=[];
function flashF(){ const m=$('#savedMsgF'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function postHidden(body){ try{ await fetch('/api/hidden',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); flashF(); }catch(e){} }
async function loadFilters(){
  await loadModVocab();   // populate the mods autocomplete BEFORE rendering rule rows reference it
  await loadDrules();
  try{ const h=await getJSON('/api/hidden'); hidden=h.patterns||[]; }catch(e){ hidden=[]; }
  renderHidden();
}
/* The persistent monster-mod catalog feeds the <datalist> the Mods matcher autocompletes against, so
   you can pick a known aura/buff id instead of recalling it. Refreshed each time the Rules tab loads. */
let modLabelMap=new Map();
async function loadModVocab(){
  let entries=[];
  try{
    const r=await getJSON('/api/mods');
    entries=r.entries||((r.mods||[]).map(id=>({id,label:id})));
  }catch(_){}
  let dl=document.getElementById('modVocab');
  if(!dl){ dl=document.createElement('datalist'); dl.id='modVocab'; document.body.appendChild(dl); }
  dl.replaceChildren(...entries.map(m=>new Option(m.label,m.id)));
  modLabelMap=new Map(entries.map(m=>[m.id.toLowerCase(),m.label]));
}
function modLabel(term){ return modLabelMap.get(term.toLowerCase())||term; }
// Return null for a malformed saved expression. Its raw editor remains available and other edits
// leave the expression intact, preserving the matcher's fail-closed semantics.
function parseModGroups(mods){
  const clauses=(mods||[]).filter(s=>s!=='');
  if(clauses.some(s=>typeof s!=='string')) return null;
  const groups=clauses.map(s=>s.split('+').map(t=>t.trim()));
  return groups.some(g=>g.some(t=>!t))?null:groups;
}
function modRuleSummary(mods){
  const groups=parseModGroups(mods);
  return groups?groups.map(g=>g.map(modLabel).join(' AND ')).join(' OR '):(mods||[]).join(', ');
}
function modBuilderHtml(r){
  const groups=parseModGroups(r.mods);
  if(!groups) return '<div class="hint-row">Correct the raw mod expression to edit its groups.</div>';
  const active=Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
  const chips=groups.map((g,gi)=>(gi?' <b>OR</b> ':'')+`<div class="modgroup${gi===active?' active':''}" data-group="${gi}" title="Select this alternative">${g.map((t,ti)=>`<span class="modterm" title="${esc(t)}">${esc(modLabel(t))}<button type="button" class="mod-remove" data-group="${gi}" data-term="${ti}" title="Remove ${esc(t)}">×</button></span>`).join(' <b>AND</b> ')}</div>`).join('');
  return `<div class="modgroups">${chips||'<span class="hint-row">Any monster mods</span>'}</div>
    <div class="modedit"><input class="matchin mod-pick" list="modVocab" placeholder="Search mod name, ID or enter a glob" autocomplete="off">
      <button type="button" class="chip mod-and">Add AND</button><button type="button" class="chip mod-or">Add OR</button></div>`;
}
function wireModBuilder(row,r,save){
  const picker=row.querySelector('.mod-pick');
  if(!picker) return;
  const commit=groups=>{ r.mods=groups.filter(g=>g.length).map(g=>g.join(' + ')); renderDrules(); save(); };
  const add=alternative=>{
    const term=picker.value.trim();
    if(!term||/[+,]/.test(term)) return;
    const groups=parseModGroups(r.mods)||[];
    const gi=alternative||!groups.length?groups.length:Math.max(0,Math.min(r._modGroup??groups.length-1,groups.length-1));
    if(gi===groups.length) groups.push([]);
    if(!groups[gi].some(t=>t.toLowerCase()===term.toLowerCase())) groups[gi].push(term);
    r._modGroup=gi; commit(groups);
  };
  row.querySelector('.mod-and').onclick=()=>add(false);
  row.querySelector('.mod-or').onclick=()=>add(true);
  picker.onkeydown=e=>{ if(e.key==='Enter'){e.preventDefault();add(false);} };
  row.querySelectorAll('.modgroup').forEach(g=>g.onclick=()=>{r._modGroup=+g.dataset.group;renderDrules();});
  row.querySelectorAll('.mod-remove').forEach(b=>b.onclick=e=>{
    e.stopPropagation(); const groups=parseModGroups(r.mods); if(!groups) return;
    const gi=+b.dataset.group; groups[gi].splice(+b.dataset.term,1);
    if(!groups[gi].length) groups.splice(gi,1);
    r._modGroup=Math.max(0,Math.min(gi,groups.length-1)); commit(groups);
  });
}

/* ── Display Rules: the unified ordered ruleset. The page holds the array, edits it, and re-POSTs
   the WHOLE list on any change (add / remove / reorder / toggle / field) — same pattern styles used. ── */
const DR_CATS=['Monster','Chest','Npc','Object','Other','Transition','Player','Tile'];
const DR_SELECTS=[['rarity','Rarity',['Normal','Magic','Rare','Unique']],['reaction','Reaction',['Hostile','Friendly']],
  ['life','Life',['Alive','Dead']],['chest','Chest',['Opened','Unopened']],['poi','POI',['Yes','No']],['encounter','Encounter',['Active','Complete']]];
let drSave=Promise.resolve();
async function saveDrules(){
  const body=JSON.stringify({rules:drules});
  drSave=drSave.catch(()=>{}).then(()=>fetch('/api/display-rules',{method:'POST',headers:{'Content-Type':'application/json'},body}));
  try{await drSave;flashF();}catch(e){}
}
async function loadDrules(){ try{ const r=await getJSON('/api/display-rules'); drules=r.rules||[]; }catch(e){ drules=[]; } renderDrules(); }
function drSel(f,l,o,cur){ return `<label class="drsel">${l}<select class="dr-cond" data-f="${f}"><option value=""${!cur?' selected':''}>any</option>`
  +o.map(x=>`<option${cur===x?' selected':''}>${x}</option>`).join('')+`</select></label>`; }
/* Concise matcher→action summary shown on the collapsed row so the list stays scannable. */
function drSummary(r){
  const p=[];
  p.push((r.categories&&r.categories.length)?r.categories.join('/'):'any type');
  if(r.match&&r.match.length) p.push('“'+r.match.join(', ')+'”');
  if(r.mods&&r.mods.length) p.push('mods: '+modRuleSummary(r.mods));
  ['rarity','reaction','life','chest','poi','encounter'].forEach(f=>{ if(r[f]) p.push(r[f]); });
  return esc(p.join(' · '));
}
function drRow(r,i){
  const open=!!r._open, cats=r.categories||[];
  const badges=(r.hide?'<span class="drbadge hide">hide</span>':'')
    +(r.navigable?'<span class="drbadge">path</span>':'');
  const body=open?`<div class="drbody">
      <div class="top"><input class="mname dr-name" value="${esc(r.name)}" placeholder="rule name"></div>
      <input class="matchin dr-match" placeholder="match: metadata terms, comma-separated (blank = any)" value="${esc((r.match||[]).join(', '))}">
      ${modBuilderHtml(r)}
      <input class="matchin dr-mods" aria-label="Raw monster mod expression" placeholder="Raw mods: Fire+Projectiles (AND), ManaSiphon (OR)" value="${esc((r.mods||[]).join(', '))}">
      <div class="mcats"><span class="mcats-lbl">Type</span>${DR_CATS.map(c=>
        `<label class="catchip${cats.includes(c)?' on':''}"><input type="checkbox" class="dr-cat" data-cat="${c}"${cats.includes(c)?' checked':''}>${c}</label>`).join('')}</div>
      <div class="drconds">${DR_SELECTS.map(([f,l,o])=>drSel(f,l,o,r[f])).join('')}</div>
      <div class="ctl">
        <label class="drflag dr-hideflag" title="hide matching entities entirely"><input type="checkbox" class="dr-hide"${r.hide?' checked':''}> Hide</label>
        ${pickerHtml(r.shape,r.color)}
        <input type="color" class="dr-color" value="${r.color||'#ffffff'}">
        <input type="range" class="op dr-op" min="0" max="100" value="${pct(r.opacity)}"><span class="opv">${pct(r.opacity)}%</span>
        <input type="number" class="numin sz dr-size" step="0.1" min="0.5" value="${r.size}">
        <input class="mname dr-label" style="flex:1;min-width:70px" value="${esc(r.label||'')}" placeholder="label (optional)">
        <label class="drflag" title="qualify as an auto-path navigation target"><input type="checkbox" class="dr-nav"${r.navigable?' checked':''}> Auto-path</label>
      </div>
    </div>`:'';
  return `<div class="mechrow drrow${r.hide?' hideon':''}${open?' open':''}${r.enabled?'':' off'}" data-i="${i}">
    <div class="drhead">
      <label class="sw" title="enabled"><input type="checkbox" class="dr-en"${r.enabled?' checked':''}><span class="track"></span><span class="knob"></span></label>
      <span class="drcaret">${open?'▾':'▸'}</span>
      <span class="drswatch" style="color:${r.color||'#fff'}">${r.hide?'':iconSvg(r.shape,r.color)}</span>
      <span class="drnm">${esc(r.name||'(unnamed)')}</span>
      <span class="drsum">${drSummary(r)}</span>
      <span class="drbadges">${badges}</span>
      <span class="drord"><button class="ordbtn dr-up" title="higher precedence">▲</button><button class="ordbtn dr-dn" title="lower precedence">▼</button></span>
      <button class="delbtn dr-del" title="remove">✕</button>
    </div>
    ${body}
  </div>`;
}
function renderDrules(){
  const host=$('#drList'); if(!host) return;
  host.innerHTML = drules.length ? drules.map(drRow).join('') : '<div class="row"><div class="rl hint-row">No display rules yet. Add one below.</div></div>';
  $$('#drList .drrow').forEach(row=>{
    const i=+row.dataset.i, r=drules[i]; if(!r) return;
    const save=saveDrules;
    // Header (always present): click anywhere except a control toggles expand.
    row.querySelector('.drhead').onclick=e=>{ if(e.target.closest('input,button,select,label,.drord')) return; r._open=!r._open; renderDrules(); };
    row.querySelector('.dr-en').onchange=e=>{ r.enabled=e.target.checked; row.classList.toggle('off',!r.enabled); save(); };
    row.querySelector('.dr-up').onclick=()=>{ if(i>0){ const t=drules[i-1]; drules[i-1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-dn').onclick=()=>{ if(i<drules.length-1){ const t=drules[i+1]; drules[i+1]=drules[i]; drules[i]=t; renderDrules(); save(); } };
    row.querySelector('.dr-del').onclick=()=>{ drules.splice(i,1); renderDrules(); save(); };
    if(!r._open) return; // body controls only exist when expanded
    const pk=row.querySelector('.iconpick');
    row.querySelector('.dr-name').onchange=e=>{ r.name=e.target.value; save(); };
    row.querySelector('.dr-match').onchange=e=>{ r.match=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); save(); };
    row.querySelector('.dr-mods').onchange=e=>{ r.mods=e.target.value.split(',').map(s=>s.trim()).filter(Boolean); delete r._modGroup; renderDrules(); save(); };
    wireModBuilder(row,r,save);
    row.querySelectorAll('.dr-cat').forEach(cb=>cb.onchange=()=>{ r.categories=[...row.querySelectorAll('.dr-cat:checked')].map(c=>c.dataset.cat); cb.closest('.catchip').classList.toggle('on',cb.checked); save(); });
    row.querySelectorAll('.dr-cond').forEach(sel=>sel.onchange=()=>{ r[sel.dataset.f]=sel.value||null; save(); });
    row.querySelector('.dr-hide').onchange=e=>{ r.hide=e.target.checked; row.classList.toggle('hideon',r.hide); save(); };
    pk.onclick=()=>openIconPicker(pk,r.shape,n=>{ r.shape=n; refreshPicker(pk,n,r.color); save(); });
    row.querySelector('.dr-color').onchange=e=>{ r.color=e.target.value; refreshPicker(pk,r.shape,r.color); save(); };
    const op=row.querySelector('.dr-op'),opv=row.querySelector('.opv'); op.oninput=()=>opv.textContent=op.value+'%'; op.onchange=()=>{ r.opacity=(+op.value)/100; save(); };
    row.querySelector('.dr-size').onchange=e=>{ const v=parseFloat(e.target.value); if(!isNaN(v)){ r.size=v; save(); } };
    row.querySelector('.dr-label').onchange=e=>{ r.label=e.target.value; save(); };
    row.querySelector('.dr-nav').onchange=e=>{ r.navigable=e.target.checked; save(); };
  });
}
$('#drAdd')?.addEventListener('click',()=>{ drules.push({enabled:true,name:'New rule',categories:[],match:[],shape:'Circle',color:'#ffd926',opacity:1,size:4,_open:true}); renderDrules(); saveDrules(); });

/* ── Add-rule picker: browse the area's live ENTITIES + terrain TILE names + monster MODS, filter,
   click to seed a rule (entity → entity rule by category; tile → Tile rule; mod → Monster rule whose
   Mods matcher targets that affix id). Removes the guesswork of typing metadata/mod ids. ── */
let _pickEl=null, _pickEnts=[], _pickTiles=[], _pickKind='all', _pickQ='';
const lastSeg=s=>((s||'').split('/').pop()||'').replace(/@\d+$/,'').replace(/\.tdt$/i,'');
function ensurePick(){
  if(_pickEl) return _pickEl;
  _pickEl=document.createElement('div'); _pickEl.id='pickPop';
  _pickEl.innerHTML=`<div class="pickbox">
    <div class="pickhead">
      <input id="pickSearch" type="search" placeholder="filter by name / metadata / tile path / mod id…">
      <span class="pickkinds"><button class="chip on" data-k="all">All</button><button class="chip" data-k="entity">Entities</button><button class="chip" data-k="tile">Tiles</button><button class="chip" data-k="mod">Mods</button></span>
      <button class="pickclose" title="close">✕</button>
    </div>
    <div class="picklist" id="pickList"></div>
    <div class="pickfoot">Click a target to add a rule for it (opens expanded to refine). Entities seed an entity rule; tiles seed a Tile rule; mods seed a Monster rule matching that affix.</div>
  </div>`;
  document.body.appendChild(_pickEl);
  _pickEl.querySelector('.pickclose').onclick=()=>_pickEl.classList.remove('open');
  _pickEl.onclick=e=>{ if(e.target===_pickEl) _pickEl.classList.remove('open'); };
  _pickEl.querySelector('#pickSearch').oninput=e=>{ _pickQ=e.target.value.toLowerCase(); renderPick(); };
  _pickEl.querySelectorAll('.pickkinds .chip').forEach(c=>c.onclick=()=>{ _pickKind=c.dataset.k; _pickEl.querySelectorAll('.pickkinds .chip').forEach(x=>x.classList.toggle('on',x===c)); renderPick(); });
  return _pickEl;
}
async function openPicker(){
  const pop=ensurePick(); pop.classList.add('open');
  _pickQ=''; _pickKind='all';
  pop.querySelector('#pickSearch').value=''; pop.querySelectorAll('.pickkinds .chip').forEach((x,j)=>x.classList.toggle('on',j===0));
  $('#pickList').innerHTML='<div class="pickempty">Loading…</div>';
  try{ _pickEnts=await getJSON('/entities?limit=1000')||[]; }catch(_){ _pickEnts=[]; }
  try{ const t=await getJSON('/api/tiles'); _pickTiles=(t&&t.tiles)||[]; }catch(_){ _pickTiles=[]; }
  renderPick(); pop.querySelector('#pickSearch').focus();
}
/* Aggregate the live entities' affix-mod ids into distinct rows: one per mod id, with a carrier
   count and a few example monster names — so you can see which auras/buffs are actually in the zone
   right now and pick one to track. (Each entity lists a mod id at most once, so count = #monsters.) */
function pickMods(){
  const map=new Map(); // modId -> {count, names:Set}
  _pickEnts.forEach(e=>{ (e.mods||[]).forEach(m=>{ if(!m)return; let v=map.get(m); if(!v){v={count:0,names:new Set()}; map.set(m,v);} v.count++; const nm=e.name||lastSeg(e.metadata); if(nm) v.names.add(nm); }); });
  return [...map.entries()].sort((a,b)=>b[1].count-a[1].count).map(([m,v])=>({
    kind:'mod', cat:'Mod', name:m, modId:m, count:v.count,
    sub:[...v.names].slice(0,4).join(', ')||'monster affix',
  }));
}
function pickItems(){
  const q=_pickQ, out=[];
  if(_pickKind==='all'||_pickKind==='entity'){
    const seen=new Set();
    _pickEnts.forEach(e=>{ const k=e.category+'|'+e.metadata; if(seen.has(k))return; seen.add(k);
      if(q && !((e.metadata||'').toLowerCase().includes(q)||(e.name||'').toLowerCase().includes(q)||(e.category||'').toLowerCase().includes(q)))return;
      out.push({kind:'entity',cat:e.category,name:e.name||lastSeg(e.metadata),sub:e.metadata,rarity:e.rarity}); });
  }
  if(_pickKind==='all'||_pickKind==='tile'){
    _pickTiles.forEach(p=>{ if(q && !p.toLowerCase().includes(q))return; out.push({kind:'tile',cat:'Tile',name:lastSeg(p),sub:p}); });
  }
  if(_pickKind==='all'||_pickKind==='mod'){
    pickMods().forEach(it=>{ if(q && !(it.name.toLowerCase().includes(q)||it.sub.toLowerCase().includes(q)))return; out.push(it); });
  }
  return out;
}
function renderPick(){
  const items=pickItems(), list=$('#pickList');
  list.innerHTML = items.length ? items.slice(0,600).map((it,i)=>
    `<div class="pickrow" data-i="${i}"><span class="pickbadge ${it.kind}">${it.kind==='tile'?'TILE':it.kind==='mod'?'MOD':esc(it.cat)}</span>`
    +`<span class="picknm">${esc(it.name)}</span><span class="picksub">${esc(it.sub)}</span>`
    +(it.kind==='mod'?`<span class="pickcount">×${it.count}</span>`:'')
    +(it.rarity&&it.rarity!=='NonMonster'?`<span class="pickrar">${esc(it.rarity)}</span>`:'')+`</div>`).join('')
    : `<div class="pickempty">No matches${(_pickEnts.length+_pickTiles.length===0)?' — are you in game?':''}.</div>`;
  $$('#pickList .pickrow').forEach(row=>row.onclick=()=>pickItem(items[+row.dataset.i]));
}
function pickItem(it){
  if(!it) return;
  let r;
  if(it.kind==='tile')
    r={enabled:true,name:it.name,categories:['Tile'],match:[lastSeg(it.sub)],shape:'Diamond',color:'#f259f2',opacity:1,size:5,navigable:true,_open:true};
  else if(it.kind==='mod')
    r={enabled:true,name:it.name,categories:['Monster'],match:[],mods:[it.modId],shape:'Star',color:'#26d9c0',opacity:1,size:6,_open:true};
  else
    r={enabled:true,name:it.name,categories:[it.cat],match:[lastSeg(it.sub)],shape:'Star',color:'#ffd926',opacity:1,size:6,_open:true};
  drules.unshift(r); renderDrules(); saveDrules();
  _pickEl.classList.remove('open');
  const first=$('#drList .drrow'); if(first) first.scrollIntoView({block:'center'});
}
$('#drPick')?.addEventListener('click',openPicker);
function renderHidden(){
  $('#hideList').innerHTML = hidden.length ? hidden.map(p=>
    `<span class="chip on" data-p="${esc(p)}">${esc(p)} <b style="margin-left:5px;cursor:pointer">&#10005;</b></span>`).join('')
    : '<span style="color:var(--ink-faint);font-size:11px;font-style:italic">Nothing hidden.</span>';
  $$('#hideList .chip').forEach(c=>c.querySelector('b').onclick=()=>{ postHidden({remove:c.dataset.p}).then(loadFilters); });
}
$('#hideAdd').onclick=()=>{
  const p=$('#hidePattern').value.trim(); if(!p) return;
  $('#hidePattern').value='';
  postHidden({add:p}).then(loadFilters);
};
$('#hidePattern').onkeydown=e=>{ if(e.key==='Enter') $('#hideAdd').click(); };

/* ── Landmarks tab: view/edit the curated map-label table (baked + user overlay) + import/export ── */
let lmEntries=[], lmAreaOnly=true, lmQ='';
function flashL(){ const m=$('#savedMsgL'); if(!m) return; m.classList.add('show'); clearTimeout(m._t); m._t=setTimeout(()=>m.classList.remove('show'),1100); }
async function loadLandmarks(){
  try{ const r=await getJSON('/api/landmarks'); lmEntries=r.entries||[]; }catch(e){ lmEntries=[]; }
  const a=$('#lmArea'); if(a && !a.value) a.value=(state&&state.areaCode)||'';
  renderLandmarks();
}
async function postLandmarks(body){
  try{ const r=await fetch('/api/landmarks',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}); const j=await r.json(); if(j&&j.entries) lmEntries=j.entries; flashL(); }catch(e){}
  renderLandmarks();
}
function lmRow(e){
  const badge=e.suppressed?'hidden':e.source;
  const del=e.suppressed?'Restore':(e.source==='user'?'Remove':'Hide');
  return `<div class="lmrow${e.suppressed?' sup':''}" data-area="${esc(e.area)}" data-pat="${esc(e.pattern)}">
    <span class="lmbadge ${badge}">${badge}</span>
    <span class="lmarea">${esc(e.area)}</span>
    <input class="mname lmlabel" value="${esc(e.label||'')}" placeholder="${e.suppressed?'(hidden)':'label'}">
    <span class="lmpath" title="${esc(e.pattern)}">${esc(e.pattern)}</span>
    <button class="delbtn lm-del">${del}</button>
  </div>`;
}
function renderLandmarks(){
  const host=$('#lmList'); if(!host) return;
  const area=(state&&state.areaCode)||'';
  const rows=lmEntries.filter(e=>{
    if(lmAreaOnly && e.area!=='*' && e.area!==area) return false;
    if(lmQ){ if(!((e.area+' '+e.pattern+' '+(e.label||'')).toLowerCase().includes(lmQ))) return false; }
    return true;
  });
  host.innerHTML = rows.length ? rows.map(lmRow).join('')
    : `<div class="row"><div class="rl hint-row">No curated landmarks${lmAreaOnly?' for this area ('+esc(area||'—')+')':''}. Add one below${lmAreaOnly?', or turn off &ldquo;This area only&rdquo;':''}.</div></div>`;
  $$('#lmList .lmrow').forEach(row=>{
    const area=row.dataset.area, pat=row.dataset.pat, e=lmEntries.find(x=>x.area===area&&x.pattern===pat); if(!e) return;
    row.querySelector('.lmlabel').onchange=ev=>postLandmarks({set:{area,pattern:pat,label:ev.target.value}});
    row.querySelector('.lm-del').onclick=()=>{
      if(e.suppressed || e.source==='user') postLandmarks({remove:{area,pattern:pat}}); // restore baked / delete user
      else postLandmarks({set:{area,pattern:pat,label:null}});                          // suppress a baked entry
    };
  });
}
$('#lmSearch')?.addEventListener('input',e=>{ lmQ=e.target.value.toLowerCase(); renderLandmarks(); });
$('#lmAreaOnly')?.addEventListener('click',()=>{ lmAreaOnly=!lmAreaOnly; $('#lmAreaOnly').classList.toggle('on',lmAreaOnly); renderLandmarks(); });
$('#lmAdd')?.addEventListener('click',()=>{
  const area=($('#lmArea').value||'').trim(), pat=($('#lmPat').value||'').trim(), label=($('#lmLabel').value||'').trim();
  if(!area||!pat||!label) return;
  $('#lmPat').value=''; $('#lmLabel').value='';
  postLandmarks({set:{area,pattern:pat,label}});
});
$('#lmExport')?.addEventListener('click',async()=>{
  try{ const txt=await (await fetch('/api/landmarks?export=1',{cache:'no-store'})).text();
    const a=document.createElement('a'); a.href=URL.createObjectURL(new Blob([txt],{type:'application/json'}));
    a.download='CustomLandmarks.json'; a.click(); URL.revokeObjectURL(a.href);
  }catch(e){}
});
$('#lmImport')?.addEventListener('click',()=>{
  const inp=document.createElement('input'); inp.type='file'; inp.accept='.json,application/json';
  inp.onchange=()=>{ const f=inp.files&&inp.files[0]; if(!f) return; const rd=new FileReader();
    rd.onload=()=>{ try{ postLandmarks({import:JSON.parse(rd.result)}); }catch(_){ alert('Invalid JSON file'); } };
    rd.readAsText(f); };
  inp.click();
});

/* ── atlas tab (read-only inspection of the map-data we can read) ── */
let atlasOptsWired=false, atlasGroupsData=[];
async function wireAtlasOpts(){
  let s; try{ s=await getJSON('/api/settings'); }catch(e){ return; }
  document.querySelectorAll('#atlasOpts [data-atset]').forEach(el=>{
    const k=el.dataset.atset;
    if(el.type==='checkbox'){ el.checked=!!s[k]; el.onchange=()=>saveSetting(k,el.checked); }
    else { el.value=s[k]; el.onchange=()=>saveSetting(k, parseFloat(el.value)); }
  });
  atlasGroupsData = Array.isArray(s.atlasGroups) ? s.atlasGroups.map(g=>({name:g.name||'',color:g.color||'#E0B341',maps:(g.maps||[]).slice()})) : [];
  renderAtlasGroups();
}
function saveAtlasGroups(){ saveSetting('atlasGroups', atlasGroupsData); }
function renderAtlasGroups(){
  const box=document.querySelector('#atlasGroups'); if(!box) return;
  if(atlasGroupsData.length===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No groups. Maps in a group draw in its colour when tracked.</span>'; return; }
  box.innerHTML = atlasGroupsData.map((g,i)=>
    '<div style="display:grid;grid-template-columns:130px 44px 1fr 60px;gap:8px;align-items:start;padding:5px 0;border-bottom:1px solid var(--line)">'
    +'<input data-gi="'+i+'" data-gf="name" value="'+esc(g.name)+'" placeholder="group name" style="width:100%">'
    +'<input data-gi="'+i+'" data-gf="color" type="color" value="'+esc(g.color)+'" style="width:40px;height:28px;padding:0;border:none;background:none">'
    +'<textarea data-gi="'+i+'" data-gf="maps" rows="2" placeholder="one map name per line" style="width:100%;resize:vertical">'+esc((g.maps||[]).join('\n'))+'</textarea>'
    +'<button class="chip" data-gdel="'+i+'">Delete</button></div>'
  ).join('');
  box.querySelectorAll('[data-gf]').forEach(el=>{
    const i=+el.dataset.gi, f=el.dataset.gf;
    el.onchange=()=>{ if(f==='maps') atlasGroupsData[i].maps=el.value.split('\n').map(x=>x.trim()).filter(Boolean); else atlasGroupsData[i][f]=el.value; saveAtlasGroups(); };
  });
  box.querySelectorAll('[data-gdel]').forEach(b=>b.onclick=()=>{ atlasGroupsData.splice(+b.dataset.gdel,1); renderAtlasGroups(); saveAtlasGroups(); });
}
document.querySelector('#atlasGroupAdd')?.addEventListener('click',()=>{ atlasGroupsData.push({name:'New group',color:'#E0B341',maps:[]}); renderAtlasGroups(); saveAtlasGroups(); });
async function loadAtlas(){
  $('#atlasStatus').textContent='reading…';
  if(!atlasOptsWired){ atlasOptsWired=true; wireAtlasOpts(); }
  try{ atlasData=await getJSON('/api/atlas'); }catch(e){ atlasData={located:false,note:'request failed'}; }
  renderAtlas();
}
function renderAtlas(){
  const d=atlasData; if(!d){ return; }
  const st=$('#atlasStatus'); const nd=d.nodes;
  if(!(nd&&nd.total)) st.textContent = d.note || 'atlas closed — open it in-game + Refresh';
  else st.textContent = nd.total+' nodes · '+nd.hasContent+' with content · '
        +(d.allKinds?.length||0)+' kind / '+(d.allTags?.length||0)+' content / '+(d.allMaps?.length||0)+' map filters';
  // Seed active rules from the overlay (once): tracked + arrow sets. Then render the filter table.
  if(atlasHl===null){ atlasHl=new Set((d.highlightTags||[]).map(t=>t.toLowerCase())); atlasNav=new Set((d.navTags||[]).map(t=>t.toLowerCase())); atlasArrow=new Set((d.arrowTags||[]).map(t=>t.toLowerCase())); }
  renderAtlasHighlight(d);
}
// Biome index → friendly-ish label (best-effort; index is the ground truth).
const BIOMES=['Grass','Sand','Swamp','Forest','Snow','Stone','Volcanic','Coast','Cave','Vaal','Water','Desert','Special'];
const biomeName=i=>(i>=0&&i<BIOMES.length)?BIOMES[i]:('biome '+i);

// Highlight-rule chips: one per distinct content tag on the atlas. Click to toggle → ONLY matching maps
// are drawn in-game. Active set is pushed to the overlay (persisted there).
// Classify a filter row into a category for the table (and grouping/colour).
function catContent(t){ const s=t.toLowerCase(); if(/not shown|\[dnt\]/.test(s))return'Hidden'; if(/boss/.test(s))return'Boss'; if(/influence/.test(s))return'Influence'; return'Mechanic'; }
function catMap(t){ const s=t.toLowerCase(); if(/citadel/.test(s))return'Citadel'; if(/tower/.test(s))return'Tower'; if(/temple/.test(s))return'Temple'; if(/vaal/.test(s))return'Vaal'; return'Map'; }
// Per-category colour (badge tint).
const CATCOL={Boss:'#e0533a',Mechanic:'#3ca0ff',Influence:'#a06cff',Hidden:'#ff5db1',Citadel:'#e0b341',Castle:'#ef8752','Usable Outpost':'#3dd68c','Player Hideout':'#ffd24d',Tower:'#2fb6a8',Temple:'#d98a2b',Vaal:'#c0395a',Unique:'#c678dd',Merchant:'#5aa9e6',Map:'#8a93a0',Type:'#d98a2b'};
function catBadge(cat){ const c=CATCOL[cat]||'#8a93a0'; return '<span style="display:inline-block;padding:1px 8px;border-radius:10px;font-size:11px;font-weight:600;background:'+c+'26;color:'+c+';border:1px solid '+c+'66">'+esc(cat)+'</span>'; }
// Build the unified filter list (content + map) with {title,count,cat,group}.
function atlasFilterRows(d){
  const rows=[];
  // Kind rows first: tracking one (e.g. "Tower") rings + routes to EVERY map of that archetype.
  (d.allKinds||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Kind',cat:t.tag}));
  // Type rows (#7): maps.json type/tags — unique / lineage / arbiter. One-click route-to-all-of-a-kind.
  (d.allDataTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Type',cat:'Type'}));
  (d.allTags||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Content',cat:catContent(t.tag),desc:t.desc}));
  (d.allMaps||[]).forEach(t=>rows.push({title:t.tag,count:t.count,group:'Map',cat:catMap(t.tag)}));
  return rows;
}
let atlasHlSort={key:'count',dir:-1};
function renderAtlasHighlight(d){
  const box=$('#atlasHlTable'); if(!box) return;
  let rows=atlasFilterRows(d);
  if(rows.length===0){ box.innerHTML='<span class="hint-row" style="padding:8px;display:block">No filters yet (open the Atlas + Refresh).</span>'; updateHlCount(); return; }
  if(atlasGroup!=='all') rows=rows.filter(r=>r.group===atlasGroup);
  const flt=($('#atlasHlFilter')?.value||'').trim().toLowerCase();
  if(flt) rows=rows.filter(r=>r.title.toLowerCase().includes(flt)||r.cat.toLowerCase().includes(flt)||r.group.toLowerCase().includes(flt));
  if(atlasHlSelOnly) rows=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||atlasArrow.has(k);});
  const k=atlasHlSort.key, dir=atlasHlSort.dir;
  rows.sort((a,b)=>{
    const ak=a.title.toLowerCase(), bk=b.title.toLowerCase();
    let v;
    if(k==='count') v=a.count-b.count;
    else if(k==='trk') v=(atlasHl.has(ak)?1:0)-(atlasHl.has(bk)?1:0);
    else if(k==='nav') v=(atlasNav.has(ak)?1:0)-(atlasNav.has(bk)?1:0);
    else if(k==='arw') v=(atlasArrow.has(ak)?1:0)-(atlasArrow.has(bk)?1:0);
    else v=(''+a[k]).localeCompare(''+b[k]);
    return v*dir || a.title.localeCompare(b.title);
  });
  const sa=key=> atlasHlSort.key===key ? (atlasHlSort.dir<0?' ▼':' ▲') : '';
  const cell='display:grid;grid-template-columns:30px 30px 34px 1fr 50px 90px;gap:8px;align-items:center;padding:5px 9px';
  let html='<div style="'+cell+';position:sticky;top:0;background:var(--panel,#1a1a1a);border-bottom:1px solid var(--line);font-weight:600;font-size:11px;text-transform:uppercase;opacity:.75">'
    +'<span data-sort="trk" title="Highlight: ring the map in-game (click to sort)" style="cursor:pointer">&#9745;'+sa('trk')+'</span>'
    +'<span data-sort="nav" title="Nav-to: draw a route to it (click to sort)" style="cursor:pointer">&#8674;'+sa('nav')+'</span>'
    +'<span data-sort="arw" title="Arrow: edge arrow toward it when off-screen (click to sort)" style="cursor:pointer">&#10148;'+sa('arw')+'</span>'
    +'<span data-sort="title" style="cursor:pointer">Title'+sa('title')+'</span>'
    +'<span data-sort="count" style="cursor:pointer;text-align:right">Count'+sa('count')+'</span>'
    +'<span data-sort="cat" style="cursor:pointer">Category'+sa('cat')+'</span></div>';
  html+=rows.map(r=>{
    const key=r.title.toLowerCase(); const trk=atlasHl.has(key), nav=atlasNav.has(key), arw=atlasArrow.has(key);
    return '<div class="hlrow" data-tag="'+esc(r.title)+'" title="click row = toggle Highlight" style="'+cell+';cursor:pointer;border-bottom:1px solid var(--line)'+((trk||nav||arw)?';background:rgba(60,160,255,.14)':'')+'">'
      +'<span style="font-size:15px">'+(trk?'☑':'☐')+'</span>'
      +'<span class="hlnav" data-tag="'+esc(r.title)+'" title="toggle nav-to (route)" style="font-size:15px;cursor:pointer;color:'+(nav?'#3ddc97':'#4a525c')+'">&#8674;</span>'
      +'<span class="hlarw" data-tag="'+esc(r.title)+'" title="toggle off-screen arrow" style="font-size:15px;cursor:pointer;color:'+(arw?'#e0b341':'#4a525c')+'">➤</span>'
      +'<span title="'+esc(r.desc||r.title)+'">'+esc(r.title)+'</span>'
      +'<span class="amono" style="text-align:right">'+r.count+'</span>'
      +'<span>'+catBadge(r.cat)+'</span></div>';
  }).join('');
  box.innerHTML=html;
  $$('#atlasHlTable [data-sort]').forEach(h=>h.onclick=()=>{ const key=h.dataset.sort; if(atlasHlSort.key===key) atlasHlSort.dir*=-1; else atlasHlSort={key,dir:(key==='count'||key==='trk'||key==='nav'||key==='arw')?-1:1}; renderAtlasHighlight(d); });
  $$('#atlasHlTable .hlnav[data-tag]').forEach(a=>a.onclick=e=>{
    e.stopPropagation(); const key=a.dataset.tag.toLowerCase();
    if(atlasNav.has(key)) atlasNav.delete(key); else atlasNav.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  $$('#atlasHlTable .hlarw[data-tag]').forEach(a=>a.onclick=e=>{
    e.stopPropagation(); const key=a.dataset.tag.toLowerCase();
    if(atlasArrow.has(key)) atlasArrow.delete(key); else atlasArrow.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  $$('#atlasHlTable .hlrow[data-tag]').forEach(row=>row.onclick=()=>{
    const key=row.dataset.tag.toLowerCase();
    if(atlasHl.has(key)) atlasHl.delete(key); else atlasHl.add(key);
    renderAtlasHighlight(d); postAtlasHighlight();
  });
  updateHlCount();
}
// Active-rule chips: one removable chip per tag that has any toggle on, showing which (✓⇢➤). Click ✕ to drop it.
function updateHlCount(){
  const box=$('#atlasActive'); if(!box) return;
  const keys=new Set([...(atlasHl||[]),...(atlasNav||[]),...(atlasArrow||[])]);
  if(keys.size===0){ box.innerHTML='<span class="hint-row" style="opacity:.6">No active rules &mdash; click a row or a Quick set.</span>'; return; }
  // Recover original-case titles from the data.
  const titleOf={}; (atlasData?atlasFilterRows(atlasData):[]).forEach(r=>titleOf[r.title.toLowerCase()]=r.title);
  const chip=k=>{ const t=titleOf[k]||k; const marks=(atlasHl.has(k)?'<span title="Highlight">&#9745;</span>':'')+(atlasNav.has(k)?'<span style="color:#3ddc97" title="Nav">&#8674;</span>':'')+(atlasArrow.has(k)?'<span style="color:#e0b341" title="Arrow">&#10148;</span>':'');
    return '<span class="achip" data-k="'+esc(k)+'" style="display:inline-flex;align-items:center;gap:5px;padding:3px 7px;margin:0 5px 5px 0;border:1px solid var(--line);border-radius:12px;font-size:12px;background:rgba(60,160,255,.10)">'+marks+'<b>'+esc(t)+'</b><span class="achipx" data-k="'+esc(k)+'" style="cursor:pointer;opacity:.6;font-weight:700">&times;</span></span>'; };
  box.innerHTML=[...keys].sort().map(chip).join('');
  $$('#atlasActive .achipx').forEach(x=>x.onclick=()=>{ const k=x.dataset.k; atlasHl.delete(k); atlasNav.delete(k); atlasArrow.delete(k); renderAtlasHighlight(atlasData); postAtlasHighlight(); });
}
// Push the active rules (original-case) to the overlay.
async function postAtlasHighlight(){
  // Build {tag,color,track,nav,arrow} rules: colour = the row's category colour, so in-game rings match the table.
  const rows=atlasData?atlasFilterRows(atlasData):[];
  const rules=rows.filter(r=>{const k=r.title.toLowerCase(); return atlasHl.has(k)||atlasNav.has(k)||atlasArrow.has(k);})
    .map(r=>{const k=r.title.toLowerCase(); return {tag:r.title, color:(CATCOL[r.cat]||'#3ca0ff'), track:atlasHl.has(k), nav:atlasNav.has(k), arrow:atlasArrow.has(k)};});
  // Retain saved targets absent from this character's current atlas.
  const posted=new Set(rules.map(r=>r.tag.toLowerCase()));
  for(const k of new Set([...atlasHl,...atlasNav,...atlasArrow])){
    if(!posted.has(k)) rules.push({tag:k,track:atlasHl.has(k),nav:atlasNav.has(k),arrow:atlasArrow.has(k)});
  }
  try{ await fetch('/api/atlas-highlight',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({rules})}); }catch(e){}
}
$('#atlasHlClear')?.addEventListener('click',()=>{ atlasHl.clear(); atlasNav.clear(); atlasArrow.clear(); if(atlasData) renderAtlasHighlight(atlasData); postAtlasHighlight(); });
$('#atlasHlFilter')?.addEventListener('input',()=>{ if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHlSelOnly')?.addEventListener('click',e=>{ atlasHlSelOnly=!atlasHlSelOnly; e.target.classList.toggle('on',atlasHlSelOnly); if(atlasData) renderAtlasHighlight(atlasData); });
$('#atlasHelp')?.addEventListener('click',()=>{ const b=$('#atlasHelpBox'); if(b) b.hidden=!b.hidden; });
// Group filter chips (All / Kind / Content / Map).
$$('[data-group]').forEach(b=>b.addEventListener('click',()=>{ atlasGroup=b.dataset.group; $$('[data-group]').forEach(x=>x.classList.toggle('on',x===b)); if(atlasData) renderAtlasHighlight(atlasData); }));
// Quick presets: select matching rows and flip the relevant toggles in one click.
const ATLAS_PRESETS={
  castles: {m:r=>r.group==='Kind'&&r.title==='Castle', trk:1,nav:1,arw:1},
  outposts:{m:r=>r.group==='Kind'&&r.title==='Usable Outpost', trk:1,nav:0,arw:0},
  citadels:{m:r=>r.cat==='Citadel'||/citadel/i.test(r.title), trk:1,nav:1,arw:1},
  deadly:  {m:r=>/deadly/i.test(r.title),                     trk:1,nav:1,arw:0},
  bosses:  {m:r=>/boss/i.test(r.title),                       trk:1,nav:0,arw:0},
  towers:  {m:r=>r.cat==='Tower'||/tower/i.test(r.title),     trk:1,nav:1,arw:0},
  uniques: {m:r=>r.cat==='Unique'||/unique/i.test(r.title),   trk:1,nav:1,arw:0},
};
$$('#atlasPresets [data-preset]').forEach(b=>b.addEventListener('click',()=>{
  const p=ATLAS_PRESETS[b.dataset.preset]; if(!p||!atlasData) return;
  atlasFilterRows(atlasData).filter(p.m).forEach(r=>{ const k=r.title.toLowerCase(); if(p.trk)atlasHl.add(k); if(p.nav)atlasNav.add(k); if(p.arw)atlasArrow.add(k); });
  renderAtlasHighlight(atlasData); postAtlasHighlight();
}));

// Live-nodes grid: each row is a real atlas node. Click a row to SELECT it → the overlay highlights
// it in-game (projection calibration loop). Selection is the set of element addresses.
function renderAtlasNodes(d, f){
  let list=d.nodeList||[];
  if(f) list=list.filter(n=> (''+n.id).includes(f) || biomeName(n.biome).toLowerCase().includes(f)
      || (n.map||'').toLowerCase().includes(f) || (n.hasContent&&'content'.includes(f))
      || (!n.visited&&'unvisited'.includes(f)) || ('biome '+n.biome).includes(f)
      || (n.tags||[]).some(t=>t.toLowerCase().includes(f)));   // match on map name + content names
  if(list.length===0){ $('#atlasList').innerHTML='<div class="hint-row">No live nodes (open the Atlas in-game, then Refresh).</div>'; return; }
  // Content nodes first (the interesting ones), then by tag count.
  list=list.slice().sort((a,b)=>((b.tags||[]).length)-((a.tags||[]).length));
  const head='<div class="arow ahead nrow"><span>Map</span><span>Content</span><span>Biome</span><span>Pos</span></div>';
  const body=list.slice(0,1200).map(n=>{
    const sel=atlasSel.has(n.el)?' sel':'';
    const hot=((n.map&&atlasHl.has(n.map.toLowerCase()))||(n.tags||[]).some(t=>atlasHl.has(t.toLowerCase())));
    const val=(n.tags&&n.tags.length)?' val':'';
    const content=(n.tags||[]).map(t=>'<span class="ntag tc">'+esc(t)+'</span>').join(' ')||'<span class="hint-row">—</span>';
    return '<div class="arow nrow'+val+sel+(hot?' sel':'')+'" data-el="'+esc(n.el)+'">'
      +'<span title="'+esc(n.map||'')+'">'+esc(n.map||'—')+(n.visited?' <span class="ntag tv">✓</span>':'')+'</span>'
      +'<span>'+content+'</span><span>'+esc(biomeName(n.biome))+'</span>'
      +'<span class="amono">('+n.x+','+n.y+')</span></div>';
  }).join('');
  $('#atlasList').innerHTML=head+body
    +'<div class="hint-row" style="margin-top:10px"><b>Click a node row to highlight it in-game</b> (drives the overlay’s atlas highlight — use it to confirm positions / calibrate). Click again to deselect. Showing '+Math.min(list.length,1200)+' of '+list.length+' nodes.</div>';
  $$('#atlasList .nrow[data-el]').forEach(row=>row.onclick=()=>{
    const el=row.dataset.el;
    if(atlasSel.has(el)) atlasSel.delete(el); else atlasSel.add(el);
    row.classList.toggle('sel',atlasSel.has(el));
    postAtlasSel();
  });
}
async function postAtlasSel(){ try{ await fetch('/api/atlas-select',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({els:[...atlasSel]})}); }catch(e){} }

$('#atlasRefresh')?.addEventListener('click',loadAtlas);
$('#atlasSearch')?.addEventListener('input',()=>{ if(atlasData) renderAtlas(); });
$$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(b=>b?.addEventListener('click',()=>{
  atlasView=b.dataset.view;
  $$('#atlasViewCatalog,#atlasViewRegion,#atlasViewNodes').forEach(x=>x.classList.toggle('on',x===b));
  renderAtlas();
}));

/* ── left rail ── */
function renderState(){
  const s=state; if(!s) return;
  const hp=Math.max(0,Math.min(100,s.hpPct||0)), mp=Math.max(0,Math.min(100,s.manaPct||0)), es=Math.max(0,Math.min(100,s.esPct||0));
  $('#hpBar').style.width=hp+'%'; $('#mpBar').style.width=mp+'%'; $('#esBar').style.width=es+'%';
  $('#hpNum').textContent=hp.toFixed(0)+'%'; $('#mpNum').textContent=mp.toFixed(0)+'%'; $('#esNum').textContent=es.toFixed(0)+'%';
  const areaName=(s.areaName&&s.areaName!==s.areaCode)?s.areaName:'';
  $('#kAreaName').textContent=areaName||s.areaCode||'—';
  $('#kArea').textContent=s.areaCode||'—';
  const act=s.areaAct||0;
  $('#kAlvl').textContent=(act?'Act '+act+' · ':'')+(s.areaLevel?('lvl '+s.areaLevel):'—');
  $('#kMap').textContent=s.mapVisible?'yes':'no';
  $('#cEnt').textContent=s.entityCount||0;
  $('#cPoi').textContent=s.poiCount||0;
  $('#cMon').textContent=(s.counts&&s.counts.Monster)||0;
  $('#cLm').textContent=s.landmarkCount||0;
  $('#areaChip').innerHTML = (areaName||s.areaCode||'—') + ' <b>·</b> ' + (s.inGame?'in game':'town/menu');

  // Runeshape monoliths (from /state): each monolith's value-tier header (best ex · anchor · N holes)
  // with its priced reward rows. Sorted server-side by value; hidden when the area has none.
  const mc=$('#monoCard'), ml=$('#monoList');
  const monos=(s.monoliths||[]).slice().sort((a,b)=>(b.bestEx||0)-(a.bestEx||0));
  if(monos.length){
    mc.hidden=false;
    ml.innerHTML = monos.map(m=>{
      const tier = (m.bestEx||0)>=30 ? '#66e066' : (m.bestEx||0)>=18 ? '#e6c84d' : '#cfcfcf';
      const hdr = (m.bestEx>0?('<b style="color:'+tier+'">'+Math.round(m.bestEx)+' ex</b> · '):'')
                + esc(m.anchor||'?') + ' · ' + (m.holes||0) + 'h' + (m.collected?' · <span style="opacity:.6">collected</span>':'');
      const rows=(m.rewards||[]).filter(r=>r.ex>0).slice(0,6)
        .map(r=>'<div style="display:flex;justify-content:space-between;gap:8px"><span>'+esc(r.name)+(r.count>1?(' ×'+r.count):'')+'</span><span style="opacity:.85">'+Math.round(r.ex)+' ex</span></div>').join('');
      return '<div style="margin:0 0 9px"><div style="margin-bottom:2px">'+hdr+'</div>'
           + '<div style="font-size:12px;opacity:.9;padding-left:8px">'+(rows||'<span style="opacity:.6">no priced rewards</span>')+'</div></div>';
    }).join('');
  } else { mc.hidden=true; ml.innerHTML=''; }

  // Zone leveling notes (from /api/zone): title + note text, hidden when there's nothing to show.
  const zn=$('#zoneNotes');
  if(zone && (zone.notes||'').trim()){
    zn.hidden=false;
    zn.innerHTML='<div class="zt">'+esc(zone.title||zone.name||'')+'</div>'+esc(zone.notes);
  } else { zn.hidden=true; }
}

/* ── expedition planner tab ── */
let expData=null, expSettings=null, expWired=false;
async function pollExpedition(forceControls){
  try{
    expData = await getJSON('/api/expedition');
    if(!expSettings || forceControls){
      expSettings = JSON.parse(JSON.stringify(expData.settings || {}));
      renderExpeditionControls();
    }
    renderExpeditionLive();
  }catch(e){}
}
async function saveExpedition(payload){
  try{
    const r = await fetch('/api/expedition/settings',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload||expSettings)});
    const j = await r.json();
    if(j && j.settings){
      expSettings = j.settings;
      const keyInput=$('[data-exps="calculateHotkey"]');
      if(keyInput) keyInput.value=expSettings.calculateHotkey||'None';
    }
    const hotkeyStatus=$('#expHotkeyStatus');
    if(hotkeyStatus){
      hotkeyStatus.textContent=j?.hotkeyConflict?'That key is already assigned to another action. The previous key is kept.':'';
      hotkeyStatus.hidden=!j?.hotkeyConflict;
    }
    const el=$('#savedMsgExp'); if(el && !j?.hotkeyConflict){ el.classList.add('show'); clearTimeout(el._t); el._t=setTimeout(()=>el.classList.remove('show'),1400); }
    pollExpedition(false);
  }catch(e){}
}
async function expAction(act){
  try{
    const r=await fetch('/api/expedition/action',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({action:act})});
    const j=await r.json();
    await pollExpedition(false);
    if(!j.ok && j.error) $('#expStatus').textContent=j.error;
  }catch(e){}
}
function renderExpeditionControls(){
  if(!expSettings || !expData) return;
  $$('[data-exp]').forEach(el=>{ el.checked = !!expSettings[el.dataset.exp]; });
  $$('[data-expc]').forEach(el=>{ if(expSettings[el.dataset.expc]) el.value = expSettings[el.dataset.expc]; });
  $$('[data-expn]').forEach(el=>{ const v=expSettings[el.dataset.expn]; if(v!==undefined) el.value = v; });
  $$('[data-exps]').forEach(el=>{ const v=expSettings[el.dataset.exps]; if(v!==undefined) el.value = v; });

  const present = new Set(expData.presentDangerKeys || []);
  const warns = new Set(expSettings.warnKeys || []);
  const dc = $('#expDangerChips');
  if(dc && expData.dangerCatalog){
    dc.innerHTML = expData.dangerCatalog.map(d=>{
      const on = warns.has(d.key);
      const here = present.has(d.key);
      const style = on ? 'border-color:#e05252;background:rgba(224,82,82,.22);color:#ffaaaa' : '';
      const dot = here ? '<span style="display:inline-block;width:7px;height:7px;border-radius:50%;background:#ff5555;margin-right:5px" title="Present in current area"></span>' : '';
      return '<button class="chip'+(on?' on':'')+'" data-warn="'+esc(d.key)+'" style="'+style+'">'+dot+esc(d.label)+'</button>';
    }).join('');
    $$('#expDangerChips [data-warn]').forEach(b=>b.onclick=()=>{
      const k=b.dataset.warn;
      const set=new Set(expSettings.warnKeys||[]);
      if(set.has(k)) set.delete(k); else set.add(k);
      expSettings.warnKeys=[...set];
      renderExpeditionControls();
      saveExpedition();
    });
  }

  const ut = $('#expUpsideTable');
  if(ut && expData.upsideCatalog){
    const rw = expSettings.remnantWeights || {};
    ut.innerHTML = expData.upsideCatalog.map(u=>{
      const cur = rw[u.key] || {multiplier:u.defMult, increase:u.defInc};
      return '<div style="display:flex;align-items:center;justify-content:space-between;gap:6px;padding:6px 8px;border:1px solid var(--border);border-radius:6px;font-size:12px">'
        +'<span>'+esc(u.label)+'</span>'
        +'<span style="display:flex;gap:4px;align-items:center">'
        +'<span style="opacity:.6">×</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="multiplier" value="'+cur.multiplier+'">'
        +'<span style="opacity:.6">+</span><input class="numin" type="number" step="0.05" min="0" max="10" style="width:52px" data-rwk="'+esc(u.key)+'" data-rwf="increase" value="'+cur.increase+'">'
        +'</span></div>';
    }).join('');
    $$('#expUpsideTable [data-rwk]').forEach(inp=>inp.onchange=()=>{
      const k=inp.dataset.rwk, f=inp.dataset.rwf;
      expSettings.remnantWeights = expSettings.remnantWeights || {};
      expSettings.remnantWeights[k] = expSettings.remnantWeights[k] || {multiplier:1, increase:0};
      expSettings.remnantWeights[k][f] = parseFloat(inp.value)||0;
      saveExpedition();
    });
  }
}
function renderExpeditionLive(){
  const d = expData; if(!d) return;
  const st = $('#expStatus');
  if(!d.settings?.enabled) st.textContent = 'Planner disabled';
  else if(!d.hasEncounter) st.textContent = 'No expedition in area';
  else if(d.detonated) st.textContent = 'detonated';
  else st.textContent = (d.isLogbook ? 'Logbook · ' : 'Map · ') + d.searchState;

  const btnStart = $('#expStart'), btnStop = $('#expStop');
  if(btnStart){ btnStart.disabled = !!d.startBlockedReason; btnStart.title=d.startBlockedReason||''; }
  if(btnStop) btnStop.hidden = d.searchState !== 'searching';

  const present = new Set(d.presentDangerKeys || []);
  $$('#expDangerChips [data-warn]').forEach(b=>{
    const has = present.has(b.dataset.warn);
    b.style.boxShadow = has ? '0 0 0 1px rgba(255,100,100,.7)' : '';
  });

  const sum = $('#expSummary');
  if(sum){
    if(!d.hasEncounter){
      sum.innerHTML = '<span style="opacity:.65;font-size:12px">Enter a map or Logbook with an Expedition encounter to scan remnants and plan explosive placement.</span>';
    } else {
      const chip = (k,v,col)=>'<span class="chip" style="cursor:default'+(col?';color:'+col:'')+'">'+k+': <b>'+v+'</b></span>';
      sum.innerHTML =
        chip('Explosives', d.counterVerified ? d.remainingExplosives+'/'+d.totalExplosives : 'HUD count unavailable', '#ffd24d') +
        chip('Radius', Math.round(d.radiusGrid)+'g'+(d.radiusBonusPct?' (+'+d.radiusBonusPct+'%)':'')) +
        chip('Range', Math.round(d.rangeGrid)+'g'+(d.rangeBonusPct?' (+'+d.rangeBonusPct+'%)':'')) +
        chip('Remnants', d.remnantCount) +
        chip('Runic', d.runicCount, '#73a6ff') +
        chip('Chests', d.chestCount, '#e6c84d') +
        (d.monolithCount ? chip('Monoliths', d.monolithCount+' ('+Math.round(d.monolithTotalEx)+' ex)', '#66e066') : '') +
        (d.caveCount ? chip('Caves', d.caveCount, '#66e066') : '') +
        (d.bossCount ? chip('Boss', d.bossCount, '#ff7300') : '') +
        (d.warningCount ? chip('Avoid (Red X)', d.warningCount, '#ff6666') : '');
    }
  }

  const sw = $('#expStepsWrap'), tbl = $('#expStepsTbl'), hdr = $('#expScoreHdr');
  if(d.plan && d.plan.steps && d.plan.steps.length){
    sw.hidden = false;
    hdr.innerHTML = 'Best Score: <b style="color:#66e066">'+d.plan.totalScore.toFixed(2)+'</b>'
      + (d.plan.totalMonolithEx>0 ? ' · Captured Monoliths: <b style="color:#ffd24d">'+Math.round(d.plan.totalMonolithEx)+' ex</b>' : '')
      + ' · '+d.plan.iterations+' iters · '+(d.plan.elapsedMs/1000).toFixed(1)+'s'
      + (d.plan.warningsHit>0 ? ' · <b style="color:#ff6666">WARNING: '+d.plan.warningsHit+' avoided remnant(s) hit</b>' : ' · <span style="color:#66e066">0 warnings hit</span>');
    tbl.innerHTML = '<tr style="border-bottom:1px solid var(--border);opacity:.7;text-align:left"><th>#</th><th>Grid</th><th>+Score</th><th>Running</th><th>+Rem</th><th>+Loot</th><th>Warn</th><th>High-Value Capture</th></tr>'
      + d.plan.steps.map(s=>'<tr style="border-bottom:1px solid rgba(255,255,255,.05)">'
        +'<td style="padding:3px 6px;color:#ffd24d">#'+s.index+'</td>'
        +'<td style="padding:3px 6px">('+s.x+','+s.y+')</td>'
        +'<td style="padding:3px 6px;color:#66e066">+'+s.scoreDiff.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+s.runningScore.toFixed(2)+'</td>'
        +'<td style="padding:3px 6px">'+(s.newRemnants||'-')+'</td>'
        +'<td style="padding:3px 6px">'+(s.newLoot||'-')+'</td>'
        +'<td style="padding:3px 6px;color:'+(s.warnings?'#ff5555':'inherit')+'">'+(s.warnings||'-')+'</td>'
        +'<td style="padding:3px 6px;color:#ffd24d">'+esc(s.note||'')+'</td></tr>').join('');
  } else { sw.hidden = true; }

  const rw = $('#expRemnantsWrap'), rl = $('#expRemnantsList');
  if(d.remnants && d.remnants.length){
    rw.hidden = false;
    rl.innerHTML = d.remnants.map(r=>{
      const bad = !!r.warning;
      const bdr = bad ? 'border-color:#e05252;background:rgba(224,82,82,.10)' : '';
      return '<div style="padding:6px 8px;border:1px solid var(--border);border-radius:6px;'+bdr+'">'
        +'<div style="display:flex;justify-content:space-between;margin-bottom:2px"><span style="opacity:.7">('+r.x+','+r.y+')</span>'
        +(bad ? '<b style="color:#ff6666">X '+esc(r.warning)+'</b>' : '<span style="color:#66e066">Safe</span>')+'</div>'
        +'<div style="opacity:.85;line-height:1.35">'+r.mods.map(m=>'<span style="color:'+(m.startsWith('-')?'#f28b82':'#81c995')+'">'+esc(m)+'</span>').join(' · ')+'</div></div>';
    }).join('');
  } else { rw.hidden = true; }
}
function wireExpedition(){
  if(expWired) return; expWired=true;
  $('#expStart')?.addEventListener('click',()=>expAction('start'));
  $('#expStop')?.addEventListener('click',()=>expAction('stop'));
  $('#expClear')?.addEventListener('click',()=>expAction('clear'));
  $('#expReset')?.addEventListener('click',()=>saveExpedition({resetDefaults:true}).then(()=>pollExpedition(true)));
  $$('[data-exp]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exp]=el.checked; saveExpedition(); }));
  $$('[data-expc]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expc]=el.value; saveExpedition(); }));
  $$('[data-expn]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.expn]=parseFloat(el.value)||0; saveExpedition(); }));
  $$('[data-exps]').forEach(el=>el.addEventListener('change',()=>{ if(!expSettings)return; expSettings[el.dataset.exps]=el.value; saveExpedition(); }));
}

wireSettings(); wireHpBars(); wireTerrain(); wireGround(); wireHover(); wireStashValue(); wireMono(); wireExchange(); wireExpedition();
/*__MAP_PREVIEW__*/
loadIcons().then(()=>{ mapPreview.redraw(); loadSettings(); loadFilters(); }); // Rules is the default tab
tick(); setInterval(tick, 1000);
</script>
</body>
</html>
""".Replace("/*__LOCALIZATION__*/", DashboardLocalization.Script)
   .Replace("/*__CONFIG_NOTES__*/", DashboardLocalization.ConfigNotes)
   .Replace("/*__MAP_PREVIEW__*/", DashboardLocalization.MapPreview);
}
