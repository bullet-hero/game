import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createHash } from 'node:crypto';
import { validate } from './validate.mjs';

function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'agent-pipeline-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const write = (name, text = '') => {
    fs.mkdirSync(path.dirname(path.join(root, name)), { recursive: true });
    fs.writeFileSync(path.join(root, name), text);
  };
  const manifest = { schemaVersion: 1, repositories: [{ id: 'main', path: '.' }], sources: [], expectedCounts: {} };
  const source = (name, target, options = {}) => {
    write(name, options.text ?? 'Original guidance\n');
    const record = { id: name, repository: 'main', kind: 'instruction', source: name, target,
      sha256: createHash('sha256').update(fs.readFileSync(path.join(root, name))).digest('hex'),
      disposition: 'migrate', ...options };
    delete record.text;
    manifest.sources.push(record);
    return record;
  };
  const run = (phase = 'cutover', options = {}) => validate({ root, manifest, phase, ...options });
  return { root, write, manifest, source, run };
}

function has(result, code, file) {
  assert.ok(result.errors.some(e => e.code === code && (!file || e.file === file)),
    `Expected ${code} at ${file ?? '*'}; got ${JSON.stringify(result.errors)}`);
}

test('baseline validates frozen sources without requiring future parent targets', t => {
  const f = fixture(t);
  f.source('CLAUDE.md', 'AGENTS.md');
  assert.deepEqual(f.run('baseline').errors, []);
  has(f.run(), 'target-missing', 'AGENTS.md');
  f.write('AGENTS.md', 'Current instructions\n');
  assert.deepEqual(f.run().errors, []);
});

test('baseline catches changed source bytes and missing source files', t => {
  const f = fixture(t);
  f.source('CLAUDE.md', 'AGENTS.md');
  f.write('CLAUDE.md', 'Changed');
  has(f.run('baseline'), 'source-hash', 'CLAUDE.md');
  fs.unlinkSync(path.join(f.root, 'CLAUDE.md'));
  has(f.run('baseline'), 'source-missing', 'CLAUDE.md');
});

test('private memory inventory rejects an unaccounted topic without publishing absolute paths', t => {
  const f = fixture(t);
  f.write('private/topic.md', 'Memory');
  const options = { memoryRoots: { main: path.join(f.root, 'private') } };
  has(f.run('baseline', options), 'memory-unaccounted', 'main/topic.md');
  f.manifest.sources.push({ id: 'memory-topic', repository: 'main', kind: 'memory', source: 'main/topic.md',
    target: null, sha256: createHash('sha256').update('Memory').digest('hex'), disposition: 'pending-reconcile' });
  assert.deepEqual(f.run('baseline', options).errors, []);
  has(f.run('cutover', options), 'disposition-pending', 'main/topic.md');
  f.manifest.sources[0].disposition = 'already-covered';
  f.manifest.sources[0].reason = 'Already represented by maintained guidance.';
  assert.deepEqual(f.run('cutover', options).errors, []);
});

test('checkout without explicitly optional local memory still requires shared guidance', t => {
  const f = fixture(t);
  f.source('CLAUDE.md', 'AGENTS.md');
  f.write('AGENTS.md', 'Required shared instructions');
  f.manifest.sources.push({ id: 'local-memory', repository: 'main', kind: 'memory', source: 'main/private.md',
    target: '.agents/local-context.md', sha256: '1'.repeat(64), disposition: 'local', reason: 'Private machine preference.' });
  f.manifest.optionalTargets = ['.agents/local-context.md'];
  assert.deepEqual(f.run().errors, []);
  fs.unlinkSync(path.join(f.root, 'AGENTS.md'));
  has(f.run(), 'target-missing', 'AGENTS.md');
  f.write('AGENTS.md', 'Required shared instructions');
  f.write('.agents/local-context.md', 'Read [legacy](.claude/rules/testing.md).');
  has(f.run(), 'legacy-reference', '.agents/local-context.md');
  f.write('.agents/local-context.md', 'Private machine preference.');
  assert.deepEqual(f.run().errors, []);
});

test('optional target declarations cannot suppress required operational guidance', t => {
  const f = fixture(t);
  f.source('CLAUDE.md', 'AGENTS.md');
  f.manifest.optionalTargets = ['AGENTS.md'];
  has(f.run(), 'optional-target-conflict', 'AGENTS.md');
  has(f.run(), 'target-missing', 'AGENTS.md');
  f.manifest.optionalTargets = [];
  f.write('AGENTS.md', 'Required instructions');
  assert.deepEqual(f.run().errors, []);
});

test('cutover rejects changed asset GUIDs and accepts the original GUID', t => {
  const f = fixture(t);
  const guid = '1234567890abcdef1234567890abcdef';
  f.source('Assets/CLAUDE.md', 'Assets/AGENTS.md', { metaGuid: guid });
  f.write('Assets/CLAUDE.md.meta', `guid: ${guid}\n`);
  f.write('Assets/AGENTS.md', 'Current guidance');
  f.write('Assets/AGENTS.md.meta', 'guid: abcdef1234567890abcdef1234567890\n');
  has(f.run(), 'target-guid', 'Assets/AGENTS.md.meta');
  f.write('Assets/AGENTS.md.meta', `guid: ${guid}\n`);
  assert.deepEqual(f.run().errors, []);
});

test('historical source references cannot mask an active legacy link', t => {
  const f = fixture(t);
  f.write('evidence.md', 'Source was [old rules](.claude/rules/testing.md).');
  f.write('AGENTS.md', 'Read [testing](.claude/rules/testing.md).');
  f.manifest.referenceFiles = [{ path: 'evidence.md', disposition: 'historical' }, { path: 'AGENTS.md', disposition: 'active' }];
  has(f.run(), 'legacy-reference', 'AGENTS.md');
  assert.ok(!f.run().errors.some(e => e.file === 'evidence.md'));
  f.write('AGENTS.md', 'Read [testing](.agents/rules/testing.md).');
  has(f.run(), 'active-link-missing', 'AGENTS.md');
  f.write('.agents/rules/testing.md', 'Current testing guidance');
  assert.deepEqual(f.run().errors, []);
});

test('historical disposition cannot hide an operational instruction, rule or skill target', t => {
  const f = fixture(t);
  for (const [kind, target] of [['instruction', 'AGENTS.md'], ['rule', 'Docs/AgentRules/testing.md'], ['skill', '.agents/skills/testing/SKILL.md']]) {
    f.source(`old-${kind}.md`, target, { kind });
    f.write(target, 'Read [legacy](.claude/rules/testing.md).');
    f.manifest.referenceFiles ??= [];
    f.manifest.referenceFiles.push({ path: target, disposition: 'historical' });
  }
  for (const record of f.manifest.sources) {
    has(f.run(), 'legacy-reference', record.target);
    has(f.run(), 'reference-disposition-conflict', record.target);
    f.write(record.target, 'Current operational guidance');
  }
  for (const item of f.manifest.referenceFiles) item.disposition = 'active';
  assert.deepEqual(f.run().errors, []);
});

test('historical memory destinations preserve old literals but check current guidance links', t => {
  const f = fixture(t);
  f.manifest.sources.push({ id: 'memory-topic', repository: 'main', kind: 'memory', source: 'main/topic.md',
    target: 'Docs/history.md', sha256: '1'.repeat(64), disposition: 'integrated' });
  f.write('Docs/history.md', 'Previously `.claude/rules/testing.md`. Now read [parent](../AGENTS.md).');
  f.manifest.referenceFiles = [{ path: 'Docs/history.md', disposition: 'historical' }];
  has(f.run(), 'active-link-missing', 'Docs/history.md');
  assert.ok(!f.run().errors.some(e => e.code === 'legacy-reference'));
  f.write('AGENTS.md', 'Current parent guidance');
  assert.deepEqual(f.run().errors, []);
});

test('active guidance checks markdown rule links and root-relative backtick parent, rule and skill paths', t => {
  const f = fixture(t);
  f.write('Assets/AGENTS.md', 'Read [rules](../Docs/AgentRules/testing.md). Also `Docs/AgentRules/testing.md`, `AGENTS.md` and `.agents/skills/testing/SKILL.md`.');
  f.manifest.referenceFiles = [{ path: 'Assets/AGENTS.md', disposition: 'active' }];
  assert.equal(f.run().errors.filter(e => e.code === 'active-link-missing').length, 4);
  f.write('Docs/AgentRules/testing.md', 'Current rule');
  f.write('AGENTS.md', 'Parent instructions');
  f.write('.agents/skills/testing/SKILL.md', 'Current skill');
  assert.deepEqual(f.run().errors, []);
});

test('inline guidance paths resolve maintained canonical shorthand without treating globs as files', t => {
  const f = fixture(t);
  f.source('old-models.md', 'sdk/Models/AGENTS.md');
  f.write('sdk/Models/AGENTS.md', 'Current model instructions');
  f.write('sdk/Models/Game/AGENTS.md', 'Read `Models/AGENTS.md`.');
  f.write('Docs/architecture.md', 'Read `Models/AGENTS.md`; patterns `Docs/AgentRules/*.md` and `.agents/skills/<name>/SKILL.md` are templates.');
  f.manifest.repositories.push({ id: 'sdk', path: 'sdk' });
  f.manifest.referenceFiles = [{ path: 'sdk/Models/Game/AGENTS.md', disposition: 'active' }, { path: 'Docs/architecture.md', disposition: 'active' }];
  assert.deepEqual(f.run().errors, []);
  f.write('Docs/architecture.md', 'Read `MissingModels/AGENTS.md`.');
  has(f.run(), 'active-link-missing', 'Docs/architecture.md');
});

test('static launch budget combines global and every ancestor instruction once', t => {
  const f = fixture(t);
  f.write('global.md', 'g'.repeat(20));
  f.write('AGENTS.md', 'a'.repeat(50));
  f.write('Assets/AGENTS.md', 'b'.repeat(40));
  f.write('Assets/Scripts/AGENTS.md', 'c'.repeat(30));
  f.manifest.launchCases = [{ id: 'nested', repositoryRoot: '.', launchDirectory: 'Assets/Scripts', globalGuidance: ['global.md'], maxBytes: 120 }];
  const result = f.run();
  has(result, 'chain-over-budget', 'nested');
  assert.equal(result.chains[0].bytes, 140);
  f.manifest.launchCases[0].maxBytes = 140;
  assert.deepEqual(f.run().errors, []);
});

test('standalone repository boundary excludes parent guidance and includes global guidance', t => {
  const f = fixture(t);
  f.write('AGENTS.md', 'p'.repeat(500));
  f.write('sdk/AGENTS.md', 'a'.repeat(40));
  f.write('sdk/src/AGENTS.md', 'b'.repeat(20));
  f.write('global.md', 'g'.repeat(10));
  f.manifest.launchCases = [{ id: 'sdk', repositoryRoot: 'sdk', launchDirectory: 'sdk/src', globalGuidance: ['global.md'], maxBytes: 70 }];
  const result = f.run('cutover', { repositoryRoot: path.join(f.root, 'sdk') });
  assert.deepEqual(result.errors, []);
  assert.equal(result.chains[0].bytes, 70);
});

test('inventory counts reject accidental record removal', t => {
  const f = fixture(t);
  f.source('CLAUDE.md', 'AGENTS.md');
  f.manifest.expectedCounts = { total: 2, byKind: { instruction: 2 } };
  has(f.run('baseline'), 'inventory-count', 'sources');
  f.manifest.expectedCounts = { total: 1, byKind: { instruction: 1 } };
  assert.deepEqual(f.run('baseline').errors, []);
});
