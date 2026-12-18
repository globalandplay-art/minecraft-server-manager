import {spawn,spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {mkdtempSync,writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import assert from 'node:assert/strict';
import {compare} from './policy.mjs';

const dir=mkdtempSync(join(tmpdir(),'msl-registry-'));
const cmd=['--no-warnings',fileURLToPath(new URL('./ledger.mjs',import.meta.url)),join(dir,'state.db')];
const source='a'.repeat(40);
function check(ok,...args) {
  const p=spawnSync(process.execPath,[...cmd,...args],{encoding:'utf8'});
  assert.equal(p.status,ok?0:1,p.stderr);
  if(ok) return JSON.parse(p.stdout);
}
writeFileSync(join(dir,'latest.txt'),'2026-12-14_23-25');
writeFileSync(join(dir,'versions.csv'),'version,time\n2026-12-14_23-25,ok');
check(false,'status');
check(true,'init','6');
check(false,'init','0');
check(true,'migrate','100');
check(false,'migrate','99');
check(false,'reserve','stable-101','stable','2026-12-14_23-25',source,dir);
const race=()=>new Promise(resolve=>{
  const p=spawn(process.execPath,[...cmd,'reserve','dev-101','dev','2026-12-15_01-00',source,dir],{stdio:'ignore'});
  p.on('exit',resolve);
});
const codes=await Promise.all(Array.from({length:8},race));
assert.equal(codes.filter(x=>x===0).length,1);
assert.equal(codes.filter(x=>x===1).length,7);
check(false,'reserve','beta-102','beta','2026-12-15_01-00',source,dir);
check(false,'reserve','dev-101','dev','2026-12-15_01-01',source,dir);
check(true,'reserve','beta-102','beta','2026-12-15_01-01',source,dir);
check(true,'reserve','stable-103','stable','2026-12-15_01-02',source,dir);
assert.equal(check(true,'status').high,103);
console.log('PASS persistence, migration, archive conflict, stale retry, same-minute conflict, 8 writers/1 winner');
const base={product:'msl',arch:'x64',platform:'windows',highWater:10};
for(const channel of ['stable','beta','dev']){
  const current={...base,channel};
  const prev={...current,buildNumber:9,sha256:'a'.repeat(64)};
  for(const target of ['stable','beta','dev']){
    const next={...prev,channel:target,buildNumber:11};
    if(channel===target) assert.equal(compare(current,next),11);
    else assert.throws(()=>compare(current,next));
  }
  assert.throws(()=>compare(current,prev));
  assert.throws(()=>compare(current,prev,'local-rollback'));
  const ticket={local:true,verified:true,previousBuild:9,failedBuild:10,sha256:prev.sha256};
  assert.equal(compare(current,prev,'local-rollback',ticket),10);
  assert.throws(()=>compare(current,prev,'local-rollback',{...ticket,sha256:'b'.repeat(64)}));
}
console.log('PASS channel matrix, remote downgrade rejection, local rollback retains high-water mark');
