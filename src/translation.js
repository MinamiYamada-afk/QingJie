'use strict';
// No text is put into document markup, URLs or persistent storage.
const engine = new Worker('translator-worker.js');
const pending = new Map();
let sequence = 0;
engine.onmessage = ({data}) => {
    const waiter = pending.get(data.id);
    if (!waiter) return;
    pending.delete(data.id);
    if (data.error) waiter.reject(new Error(data.error.message || 'worker'));
    else waiter.resolve(data.result);
};
const send = message => window.chrome.webview.postMessage(message);
engine.onerror = () => send({error:'worker'});
const run = (name, ...args) => new Promise((resolve, reject) => {
    const id = ++sequence;
    pending.set(id, {resolve, reject});
    engine.postMessage({id,name,args});
});
async function localFile(name) {
    const response = await fetch(name, {cache:'no-store', credentials:'omit'});
    if (!response.ok) throw new Error('model');
    return response.arrayBuffer();
}
async function translate(request) {
    const dir = request.english ? 'enzh' : 'zhen';
    const pair = {from:dir.slice(0,2), to:dir.slice(2)};
    const vocabs = request.english ? ['srcvocab.enzh.spm','trgvocab.enzh.spm'] : ['vocab.zhen.spm'];
    const files = await Promise.all(['model.'+dir+'.intgemm.alphas.bin','lex.50.50.'+dir+'.s2t.bin', ...vocabs].map(localFile));
    await run('loadTranslationModel',pair,{model:files[0],shortlist:files[1],vocabs:files.slice(2)});
    const result = [];
    for (let i=0;i<request.lines.length;i+=12) {
        const texts=request.lines.slice(i,i+12).map(text=>({text,html:false,qualityScores:false}));
        const rows=await run('translate',{models:[pair],texts});
        result.push(...rows.map(row=>row.target.text.trim()));
    }
    send({result});
}
window.chrome.webview.addEventListener('message',event=>{
    translate(event.data).catch(()=>send({error:'translate'}));
});
run('initialize',{}).then(()=>send({ready:true})).catch(()=>send({error:'initialize'}));
