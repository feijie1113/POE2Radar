// Only standalone stars are slots. A*, */? and glob examples are literal UI text.
function makeTranslator(dict){
  const patterns=Object.keys(dict)
    .filter(key=>/(^|\s|')\*(?=$|[\s.,'])/.test(key))
    .sort((a,b)=>b.length-a.length)
    .map(key=>({
      regex:new RegExp('^'+key.split('*').map(part=>part.replace(/[.*+?^{}$()|[\]\\]/g,'\\$&')).join('(.*?)')+'$'),
      parts:dict[key].split('*')
    }));
  return value=>{
    if(Object.hasOwn(dict,value)) return dict[value];
    for(const {regex,parts} of patterns){
      const match=regex.exec(value);
      if(match) return parts.map((part,i)=>(i?match[i]:'')+part).join('');
    }
    return null;
  };
}

/* Apply exact UI-string translations from a separate resource. Dynamic area, item, monster, and
   metadata names stay in their original game language because only known interface phrases match. */
async function installTraditionalChinese(){
  try{
    const resource=await getJSON('/api/i18n/zh-TW');
    if(!resource || typeof resource!=='object') return;
    const dict=Object.create(null);
    for(const [key,value] of Object.entries(resource)) dict[key.trim()]=value;
    document.documentElement.lang='zh-Hant-TW';
    const translateValue=makeTranslator(dict);
    const translateText=node=>{
      if(node.nodeType!==Node.TEXT_NODE || node.parentElement?.closest('script,style,textarea,[translate="no"]')) return;
      const original=node.nodeValue||'', value=original.trim(), translated=translateValue(value);
      if(translated && translated!==value) node.nodeValue=original.replace(value,()=>translated);
    };
    const translateAttributes=el=>{
      if(el.nodeType!==Node.ELEMENT_NODE) return;
      for(const name of ['title','placeholder','aria-label']){
        const value=el.getAttribute(name);
        const translated=value ? translateValue(value) : null;
        if(translated && translated!==value) el.setAttribute(name,translated);
      }
    };
    const translateTree=root=>{
      if(root.nodeType===Node.TEXT_NODE) translateText(root);
      else if(root.nodeType===Node.ELEMENT_NODE){
        translateAttributes(root);
        const walker=document.createTreeWalker(root,NodeFilter.SHOW_TEXT);
        while(walker.nextNode()) translateText(walker.currentNode);
        root.querySelectorAll?.('[title],[placeholder],[aria-label]').forEach(translateAttributes);
      }
    };
    const observer=new MutationObserver(records=>{
      for(const record of records){
        if(record.type==='characterData') translateText(record.target);
        else if(record.type==='attributes') translateAttributes(record.target);
        else record.addedNodes.forEach(translateTree);
      }
      // Discard only writes made by this synchronous translation pass.
      observer.takeRecords();
    });
    translateTree(document.head);
    translateTree(document.body);
    observer.observe(document.body,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['title','placeholder','aria-label']});
  }catch(e){ /* Keep the dashboard usable in English if the local resource cannot be read. */ }
}
installTraditionalChinese();
