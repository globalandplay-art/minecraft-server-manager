import assert from 'node:assert/strict';

// This is distribution policy, not a client installer. Only call after signature verification.
export function compare(current, incoming, operation='remote', receipt=null) {
  assert(['stable','beta','dev'].includes(current.channel));
  assert.equal(current.channel,incoming.channel,'channel switch requires separate authorization');
  for (const key of ['platform','arch','product']) {
    assert(current[key] && current[key]===incoming[key],key);
  }
  for(const n of [current.highWater,incoming.buildNumber]) assert(Number.isSafeInteger(n) && n>0);
  if(operation==='remote') {
    assert(incoming.buildNumber>current.highWater,'replay or downgrade');
    return incoming.buildNumber;
  }
  assert.equal(operation,'local-rollback');
  assert(receipt?.verified && receipt.local && receipt.failedBuild===current.highWater);
  assert(incoming.buildNumber<current.highWater);
  assert.equal(receipt.previousBuild,incoming.buildNumber);
  assert(/^[a-f0-9]{64}$/.test(incoming.sha256) && receipt.sha256===incoming.sha256);
  return current.highWater; // preserve highest accepted number after restoring known-good local bytes
}
