import assert from 'node:assert/strict';
import {createHash,sign,verify} from 'node:crypto';
import {execFileSync} from 'node:child_process';

const encode = value => Buffer.from(JSON.stringify(value));
export const hash = value => createHash('sha256').update(encode(value)).digest('hex');
const hex = /^[a-f0-9]{64}$/;
const sha = /^[a-f0-9]{40}$/;
const steps = ['reserved','built','accepted','signed','ready','published'];
function validateVersion(v) {
  assert(/^\d{4}-\d\d-\d\d_\d\d-\d\d$/.test(v));
  const iso=v.slice(0,10)+'T'+v.slice(11,13)+':'+v.slice(14)+':00.000Z';
  assert.equal(new Date(iso).toISOString(),iso);
}
export function replay(log,policy) {
  assert(['simulation','production'].includes(policy.scope));
  assert(Number.isSafeInteger(policy.floor) && policy.floor>=0);
  assert(sha.test(policy.repoCommit) && policy.repositoryId);
  const domain=hash(policy);
  const requests=new Map();
  let high=policy.floor, latest=policy.lastVersion, delivered=policy.floor, previous=domain;
  validateVersion(latest);
  for (const item of log) {
    const {body,signature}=item;
    assert(verify(null,encode(body),policy.publicKey,Buffer.from(signature,'base64')),'signature');
    assert.equal(body.domain,domain);
    assert.equal(body.previous,previous,'fork or missing event');
    assert(sha.test(body.source) && /^[0-9a-f-]{36}$/.test(body.request));
    assert((policy.scope==='simulation'?['dev']:['stable','beta']).includes(body.channel));
    const old=requests.get(body.request);
    if (!old) {
      assert.equal(body.state,'reserved');
      assert.equal(body.number,high+1);
      assert(Number.isSafeInteger(body.number));
      validateVersion(body.version);
      assert(body.version>latest,'non-increasing minute');
      assert.equal(body.artifact,null);
      latest=body.version;
      high=body.number;
    } else {
      for(const key of ['version','number','channel','source']) assert.equal(body[key],old[key]);
      assert([...steps,'failed'].includes(body.state));
      assert(!['published','failed'].includes(old.state),'terminal');
      if(body.state!=='failed') {
        assert.equal(body.state,steps[steps.indexOf(old.state)+1]);
        assert(hex.test(body.artifact));
        if(['ready','published'].includes(body.state)) assert(body.number>delivered,'stale');
        if(body.state==='published') delivered=body.number;
      } else assert.equal(body.artifact,old.artifact);
      if(old.artifact) assert.equal(body.artifact,old.artifact);
    }
    assert(hex.test(body.evidence),'missing evidence digest');
    requests.set(body.request,body);
    previous=hash(item);
  }
  return {high,latest,previous,requests};
}
export function append(log,policy,key,request,fields){
  const {high,previous,requests}=replay(log,policy);
  const old=requests.get(request);
  const body={...(old??{number:high+1,artifact:null}),...fields,request,domain:hash(policy),previous};
  const next=[...log,{body,signature:sign(null,encode(body),key).toString('base64')}];
  replay(next,policy);
  return next;
}
// The caller supplies the checkpoint from a separately controlled, pinned witness.
export function attest(log,policy,witness,expected) {
  const result=replay(log,policy);
  assert.equal(witness.domain,hash(policy));
  assert.equal(result.high,witness.high);
  assert.equal(result.previous,witness.tip);
  assert.equal(log.length,witness.count);
  const row=result.requests.get(expected.request);
  assert(row && row.state!=='failed');
  for(const k of ['request','source','number','channel','version','state','artifact']) assert.equal(row[k],expected[k],k);
  return row;
}
export function recover(backup,policy,witness) {
  const state=replay(backup,policy);
  assert.equal(witness.domain,hash(policy));
  assert.equal(state.high,witness.high);
  assert.equal(state.previous,witness.tip);
  assert.equal(backup.length,witness.count);
  return structuredClone(backup);
}
// One parent, no merge, no forced update. A failed push must be reconciled by rereading the tip.
export function pushTest(ref,parent,next) {
  const git=(...args)=>execFileSync('git',args,{encoding:'utf8'}).trim();
  assert(/^refs\/heads\/ledger-test\/[a-z0-9-]+$/.test(ref));
  assert(sha.test(parent)&&sha.test(next));
  assert.equal(git('show','-s','--format=%P',next),parent);
  assert.equal(git('ls-remote','origin',ref).split(/\s/)[0],parent);
  git('push','origin',next+':'+ref);
}
