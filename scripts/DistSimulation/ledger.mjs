// Single trusted coordinator. Never place the SQLite ledger on a runner or a network share.
import { DatabaseSync } from 'node:sqlite';
import { readFileSync, existsSync, realpathSync, openSync, closeSync } from 'node:fs';
import { join } from 'node:path';
import assert from 'node:assert/strict';
import { createHash, verify } from 'node:crypto';

const [file, action, ...args] = process.argv.slice(2);
const number = n => { n=Number(n); assert(Number.isSafeInteger(n) && n>=0); return n };
const hash = b => createHash('sha256').update(b).digest('hex');
const id = x => { assert(/^[a-zA-Z0-9._-]{1,100}$/.test(x)); return x };
const valid = v => {
  assert(/^\d{4}-\d\d-\d\d_\d\d-\d\d$/.test(v));
  const iso=v.slice(0,10)+'T'+v.slice(11,13)+':'+v.slice(14)+':00.000Z';
  assert.equal(new Date(iso).toISOString(),iso);
  return v;
};
if(action==='init') {
  number(args[0]);
  closeSync(openSync(file,'wx',0o600));
} else assert(existsSync(file),'Missing ledger: restore trusted backup, never reset');
const db=new DatabaseSync(realpathSync(file));
db.exec('PRAGMA busy_timeout=15000; PRAGMA synchronous=FULL; BEGIN IMMEDIATE');
const get=(sql,...params)=>db.prepare(sql).get(...params);
const run=(sql,...params)=>db.prepare(sql).run(...params);
let result;
try {
  if(action==='init'){
    db.exec(`CREATE TABLE counter (id INTEGER PRIMARY KEY CHECK(id=1), high INTEGER NOT NULL);
      CREATE TABLE builds (buildNumber INTEGER PRIMARY KEY, request TEXT UNIQUE NOT NULL,
        version TEXT UNIQUE NOT NULL, channel TEXT NOT NULL, source TEXT NOT NULL,
        digest TEXT, delivered INTEGER DEFAULT 0);`);
    run('INSERT INTO counter VALUES(1,?)',number(args[0]));
    result={high:number(args[0])};
  } else {
    const high=number(get('SELECT high FROM counter WHERE id=1').high);
    assert(high>=get('SELECT coalesce(max(buildNumber),0) AS n FROM builds').n);
    if(action==='migrate'){
      const n=number(args[0]); assert(n>=high,'counter rollback');
      run('UPDATE counter SET high=?',n); result={high:n};
    } else if(action==='reserve'){
      const [request,channel,version,source,versions]=args;
      id(request); valid(version);
      assert(['stable','beta','dev'].includes(channel));
      assert(/^[a-f0-9]{40}$/.test(source));
      // Existing MSL-Versions archive is read-only. Never change latest.txt.
      const csv=readFileSync(join(versions,'versions.csv'),'utf8').replace(/^\uFEFF/,'');
      const rows=csv.trim().split(/\r?\n/).slice(1).map(l=>l.split(',')[0].replaceAll('"',''));
      const latest=readFileSync(join(versions,'latest.txt'),'utf8').trim();
      assert(rows.includes(latest),'invalid versions index');
      assert(!rows.includes(version) && !existsSync(join(versions,version)) && !existsSync(join(versions,version+'.zip')),'archived version');
      assert(version>latest && version>(get('SELECT MAX(version) AS v FROM builds').v??''),'minute conflict or clock rollback');
      const next=number(high+1);
      run('INSERT INTO builds(buildNumber,request,version,channel,source) VALUES(?,?,?,?,?)',next,request,version,channel,source);
      run('UPDATE counter SET high=?',next);
      result=get('SELECT * FROM builds WHERE buildNumber=?',next);
    } else {
      const [request,dir,rootHash,stage]=args;
      const row=get('SELECT * FROM builds WHERE request=?',id(request));
      assert(row && !row.delivered,'missing or immutable');
      const read=n=>readFileSync(join(dir,n));
      const root=read('test-root.pem');
      assert.equal(row.channel,'dev','production not enabled');
      assert.equal(hash(root),rootHash,'use independent signing-job fingerprint');
      const parse=(n,key)=>{
        const b=read(n);
        assert(verify(null,b,key,read(n+'.sig')));
        return JSON.parse(b);
      };
      const trust=parse('test-trust.json',root);
      const key=trust.authorizedKeys[0];
      assert(key.environment==='development' && !trust.revokedKeyIds.includes(key.keyId));
      const m=parse('update.json',key.publicKeyPem);
      const meta=parse('identity.json',key.publicKeyPem);
      const name='MSL-'+row.version+'-win-x64.exe';
      assert.equal(m.fileName,name);
      const bytes=read(name);
      const digest=hash(bytes);
      for(const [k,v] of Object.entries({channel:row.channel,version:row.version,buildNumber:row.buildNumber,
        platform:'windows',arch:'x64',fileSize:bytes.length,sha256:digest,keyId:key.keyId,product:'msl',schemaVersion:1})) assert.equal(m[k],v,k);
      assert.equal(meta.source,row.source);
      assert.equal(meta.request,row.request);
      assert.equal(meta.manifest,hash(read('update.json')));
      assert.equal(meta.files,hash(read(name+'.files.tsv')));
      assert.equal(read('source.txt').toString().trim(),row.source);
      assert(Date.parse(m.expiresAt)>Date.now() && Date.parse(trust.expiresAt)>Date.now());
      assert.equal(action,'record');
      assert(['verified','delivered'].includes(stage));
      if(stage==='verified') assert(!row.digest);
      else assert.equal(row.digest,digest);
      assert(!get('SELECT 1 FROM builds WHERE delivered=1 AND buildNumber>?',row.buildNumber),'remote downgrade');
      run('UPDATE builds SET digest=?,delivered=? WHERE request=?',digest,Number(stage==='delivered'),request);
      result=get('SELECT * FROM builds WHERE request=?',request);
    }
  }
  db.exec('COMMIT');
  console.log(JSON.stringify(result));
} catch(e) { db.exec('ROLLBACK'); throw e } finally { db.close() }
