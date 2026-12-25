'use strict';
// Optional, offline failure injection. No model files or browser required.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const script = fs.readFileSync(path.join(__dirname, '../lib/language/translator-worker.js'), 'utf8');
const worker = vm.runInNewContext(script + '\nworker', {self: {addEventListener() {}}});

function exercise(fail, pivot = false) {
    const live = new Set();
    function step(name) {
        if (fail === name) throw new Error(name);
    }
    class Handle {
        constructor(name) {
            step(name);
            live.add(this);
        }
        delete() {
            assert.ok(live.delete(this), 'double delete');
        }
    }
    worker.module = {
        VectorString: class extends Handle {
            push_back() { step('input'); }
        },
        VectorResponseOptions: class extends Handle {
            constructor() { super('allocation'); }
            push_back() { step('option'); }
        }
    };
    worker.models = new Map();
    function translate() {
        step('translate');
        return Object.assign(new Handle(), {
            get(i) {
                step('get');
                return Object.assign(new Handle(), {
                    getTranslatedText() { step('conversion'); return 'value' + i; }
                });
            }
        });
    }
    worker.service = pivot ? {translateViaPivoting: translate} : {translate};
    const run = () => worker.translate({models: pivot ? [{}, {}] : [{}], texts: [{text:'a'}, {text:'b'}]});
    if (fail) assert.throws(run, {message:fail});
    else assert.equal(run()[1].target.text, 'value1');
    assert.equal(live.size, 0, 'unreleased handles after ' + (fail || 'success'));
}
for (const fail of ['input','allocation','option','translate','get','conversion',null]) exercise(fail);
exercise(null, true);
console.log('Worker cleanup PASS 8');
