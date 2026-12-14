import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {writeFileSync} from 'node:fs';
import {attest,recover,replay,hash} from './gate.mjs';

// Test-only anchors. No production root or fallback to an untrusted branch.
const genesis='d9788ca5ee3c0b97b9042f8e566701ebaed76139';
const primary='f6bfab0769b152038c0398000aaecf5f92caa7e4';
const backup='40a5637c2fffa8c0884c34b4665afc9da6876b45';
const witness={"domain":"b9ab329ee931db537261a4596b7207e23223fd85900b9853b9c2b02f31670ee6","high":103,"tip":"3e69d40963e13d06c913389521779c2f920b70e5394c89043d3fd73774d67d8c","count":8};
const expected={"number":103,"artifact":"64775c503c75375589589ff6a8e76cf5bac8154aa384bbcffe1d0daf27a86eef","version":"2026-12-15_00-27","source":"6472f57e52c9e6e43e3ed28f65714e8be4aaaca1","channel":"dev","state":"published","request":"1361f1a4-e98f-43ce-a93a-653907d1e77e"};
const git=(...args)=>execFileSync('git',args,{encoding:'utf8'}).trim();
const read=(ref,file)=>JSON.parse(git('show',ref+':'+file+'.json'));
for(const [ref,commit] of [['ledger-test/dist004003a-20261215',primary],['ledger-test/backup-20261215',backup]]){
  git('fetch','--no-tags','origin','refs/heads/'+ref);
  assert.equal(git('rev-parse','FETCH_HEAD'),commit,'unexpected branch tip');
}
const policy=read(genesis,'policy');
assert.equal(policy.scope,'simulation');
assert.equal(hash(policy),witness.domain);
assert.deepEqual(read(genesis,'events'),[]);
const log=read(primary,'events');
const commits=git('rev-list','--reverse',genesis+'..'+primary).split('\n');
assert.equal(commits.length,log.length);
for(const [index,commit] of commits.entries()){
  assert.equal(git('show','-s','--format=%P',commit),commits[index-1]??genesis);
  assert.deepEqual(read(commit,'policy'),policy);
  const prefix=read(commit,'events');
  assert.deepEqual(prefix,log.slice(0,index+1));
  replay(prefix,policy);
}
const row=attest(log,policy,witness,expected);
assert.deepEqual(read(backup,'witness'),witness);
const restored=recover(read(backup,'events'),read(backup,'policy'),witness);
assert.deepEqual(restored,log);
assert.throws(()=>recover(restored.slice(0,-1),policy,witness));
writeFileSync('verified-checkpoint.json',JSON.stringify({policy,witness,log,primary,backup}));
console.log('PASS pinned Git history, signed reservation, backup recovery and truncation rejection',row.number,row.source);
