import fs from 'node:fs';
import path from 'node:path';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';

const historical = new Set(['historical', 'migration-source']);
const completed = new Set(['migrate', 'migrated', 'integrated', 'already-covered', 'superseded', 'local', 'retired', 'historical', 'migration-source']);
const noTarget = new Set(['already-covered', 'superseded', 'local', 'retired', 'historical', 'migration-source']);
const slash = value => value.replaceAll('\\', '/');
const hash = file => createHash('sha256').update(fs.readFileSync(file)).digest('hex');
const inside = (root, file) => { const relative = path.relative(root, file); return relative !== '..' && !relative.startsWith(`..${path.sep}`) && !path.isAbsolute(relative); };
const guid = file => fs.existsSync(file) ? fs.readFileSync(file, 'utf8').match(/^guid:\s*([a-f0-9]{32})\s*$/mi)?.[1].toLowerCase() : undefined;

/** Static migration checks only. Actual instruction discovery requires a separate runtime smoke test. */
export function validate({ root, manifest, phase = 'baseline', memoryRoots = {}, repositoryRoot, globalGuidance = [] }) {
  root = path.resolve(root);
  const errors = [], chains = [];
  const fail = (code, file, message) => errors.push({ code, file, message });
  const resolve = (file, label = file) => {
    if (typeof file !== 'string' || !file || path.isAbsolute(file) || /^[a-z]:/i.test(file)) {
      fail('manifest-path', label, 'Expected a nonempty path relative to the parent repository.'); return null;
    }
    const result = path.resolve(root, file);
    if (!inside(root, result)) { fail('manifest-path', label, 'Path escapes the parent repository.'); return null; }
    return result;
  };
  if (!['baseline', 'cutover'].includes(phase)) fail('phase', phase, 'Expected baseline or cutover.');
  if (manifest.schemaVersion !== 1 || !Array.isArray(manifest.sources) || !Array.isArray(manifest.repositories)) {
    fail('manifest-schema', 'manifest', 'Expected schemaVersion 1, repositories and sources arrays.');
    return { errors, chains };
  }
  const sources = manifest.sources, repositories = manifest.repositories;
  const counts = {
    repositories: repositories.length,
    populatedSubmodules: repositories.filter(r => r.path !== '.').length,
    totalSources: sources.length, total: sources.length,
    metadataGuids: sources.filter(s => s.metaGuid).length,
    rootSkills: sources.filter(s => s.kind === 'skill' && s.repository === repositories[0]?.id).length,
    docsSkills: sources.filter(s => s.kind === 'skill' && s.repository !== repositories[0]?.id).length,
    memoryIndexes: sources.filter(s => s.kind === 'memory' && /\/MEMORY\.md$/i.test(s.source)).length,
  };
  for (const [kind, key] of Object.entries({ instruction: 'instructions', rule: 'rules', skill: 'skills', config: 'config', memory: 'memory' }))
    counts[key] = sources.filter(s => s.kind === kind).length;
  for (const owner of ['main', 'docs']) {
    const memory = sources.filter(s => s.kind === 'memory' && s.source.startsWith(`${owner}/`));
    counts[`${owner}MemoryInputs`] = memory.length;
    counts[`${owner}MemoryTopics`] = memory.filter(s => !/\/MEMORY\.md$/i.test(s.source)).length;
  }
  for (const [key, expected] of Object.entries(manifest.expectedCounts ?? {})) {
    if (typeof expected === 'number' && counts[key] !== expected)
      fail('inventory-count', 'sources', `${key}: expected ${expected}, found ${counts[key] ?? 'unsupported count'}.`);
    if (key === 'byKind' || key === 'instructionsByRepository') {
      for (const [group, count] of Object.entries(expected)) {
        const actual = sources.filter(s => key === 'byKind' ? s.kind === group : s.kind === 'instruction' && s.repository === group).length;
        if (actual !== count) fail('inventory-count', 'sources', `${key}.${group}: expected ${count}, found ${actual}.`);
      }
    }
  }
  const ids = new Set(), memorySources = new Set();
  const referenceFiles = new Map(), operationalTargets = new Set();
  const optionalTargets = new Set();
  for (const name of manifest.optionalTargets ?? []) {
    const file = resolve(name);
    if (!file) continue;
    const owners = sources.filter(record => [record.target, ...(record.destinations ?? [])]
      .some(target => typeof target === 'string' && path.resolve(root, target) === file));
    if (!owners.length || owners.some(record => record.kind !== 'memory' || record.disposition !== 'local'))
      fail('optional-target-conflict', name, 'Only exact targets owned exclusively by local memory records may be optional.');
    else optionalTargets.add(file);
  }
  for (const record of sources) {
    if (ids.has(record.id)) fail('source-duplicate', record.source, `Duplicate source ID ${record.id}.`);
    ids.add(record.id);
    if (!repositories.some(r => r.id === record.repository)) fail('source-repository', record.source, `Unknown repository ${record.repository}.`);
    if (!/^[a-f0-9]{64}$/i.test(record.sha256 ?? '')) fail('source-hash-format', record.source, 'Expected SHA-256 hex digest.');
    let source;
    if (record.kind === 'memory') {
      memorySources.add(record.source);
      const match = /^(main|docs)\/([^/\\]+\.md)$/i.exec(record.source ?? '');
      if (!match) fail('memory-path', record.source, 'Expected logical main/<basename>.md or docs/<basename>.md.');
      else if (memoryRoots[match[1]]) source = path.join(memoryRoots[match[1]], match[2]);
    } else source = resolve(record.source);
    if (phase === 'baseline' && source) {
      if (!fs.existsSync(source)) fail('source-missing', record.source, 'Source file is missing.');
      else if (hash(source) !== record.sha256) fail('source-hash', record.source, 'Source bytes differ from the frozen inventory.');
      if (record.metaGuid && guid(`${source}.meta`) !== record.metaGuid.toLowerCase())
        fail('source-guid', `${record.source}.meta`, 'Source metadata GUID differs from inventory.');
    }
    const targets = [...new Set([record.target, ...(record.destinations ?? [])].filter(Boolean))];
    for (const target of targets) {
      const file = resolve(target);
      if (file && ['instruction', 'rule', 'skill'].includes(record.kind)) operationalTargets.add(file);
      if (phase === 'cutover' && file) {
        if (!fs.existsSync(file) && !optionalTargets.has(file)) fail('target-missing', target, `Target for ${record.source} is missing.`);
        if (record.metaGuid && target === record.target && guid(`${file}.meta`) !== record.metaGuid.toLowerCase())
          fail('target-guid', `${target}.meta`, 'Moved metadata must preserve the source GUID.');
      }
      referenceFiles.set(target, 'active');
    }
    if (phase === 'cutover') {
      if (!completed.has(record.disposition)) fail('disposition-pending', record.source, `Unresolved disposition ${record.disposition}.`);
      if (!targets.length && !noTarget.has(record.disposition)) fail('target-unaccounted', record.source, 'Completed migration requires a target.');
      if (!targets.length && noTarget.has(record.disposition) && !record.reason)
        fail('disposition-reason', record.source, 'A disposition without a target requires a reason.');
    }
  }
  // Private paths are supplied by the caller and are never copied into diagnostics or the manifest.
  for (const [owner, directory] of Object.entries(memoryRoots)) {
    for (const name of fs.readdirSync(directory).filter(name => name.endsWith('.md'))) {
      const logical = `${owner}/${name}`;
      if (!memorySources.has(logical)) fail('memory-unaccounted', logical, 'Private memory input has no manifest record.');
    }
  }
  if (phase !== 'cutover') return { errors, chains };
  for (const item of manifest.referenceFiles ?? []) {
    if (!['active', ...historical].includes(item.disposition)) fail('reference-disposition', item.path, 'Expected active, historical or migration-source.');
    referenceFiles.set(item.path, item.disposition);
  }
  for (const [name, disposition] of referenceFiles) {
    const file = resolve(name);
    if (!file) continue;
    if (historical.has(disposition) && operationalTargets.has(file))
      fail('reference-disposition-conflict', name, 'Operational instruction, rule and skill targets cannot have historical reference exemptions.');
    const allowLegacy = historical.has(disposition) && !operationalTargets.has(file);
    if (!fs.existsSync(file)) {
      if (!allowLegacy && !optionalTargets.has(file)) fail('reference-missing', name, 'Active reference file is missing.');
      continue;
    }
    const repository = repositories.map(r => path.resolve(root, r.path)).filter(repo => inside(repo, file)).sort((a, b) => b.length - a.length)[0] ?? root;
    const lines = fs.readFileSync(file, 'utf8').split(/\r?\n/);
    lines.forEach((line, index) => {
      if (!allowLegacy && /(?:^|[^\w])(?:\.claude(?:[\\/]|\b)|CLAUDE\.md\b)/i.test(line))
        fail('legacy-reference', name, `Line ${index + 1}: active guidance still references a legacy instruction path.`);
      if (!name.endsWith('.md')) return;
      const links = [...line.matchAll(/\]\(([^)]+)\)/g)].map(match => ({ text: match[1], inline: false }));
      links.push(...[...line.matchAll(/`([^`\s]+)`/g)].map(match => ({ text: match[1], inline: true })));
      for (const { text, inline } of links) {
        const link = text.replace(/^<|>$/g, '').split('#')[0];
        if (!/(?:^|\/)(?:\.agents\/(?:rules|skills)\/[^\s]+\.md|Docs\/AgentRules\/[^/\s]+\.md|AGENTS(?:\.override)?\.md)$/.test(link) || /^[a-z]+:/i.test(link)) continue;
        if (inline && /[*{}<>]/.test(link)) continue;
        const base = inline && /^(?:Docs\/|\.agents\/|AGENTS(?:\.override)?\.md$)/.test(link) ? repository
          : inline && /^(?:Assets\/|DocsPublic\/|BH\.MCP\/)/.test(link) ? root : path.dirname(file);
        const candidates = [path.resolve(base, decodeURIComponent(link))];
        if (inline && !/^(?:\.|Assets\/|Docs\/|DocsPublic\/|BH\.MCP\/|AGENTS(?:\.override)?\.md$)/.test(link)) {
          candidates.push(path.resolve(repository, decodeURIComponent(link)));
          const matches = [...operationalTargets].filter(target => slash(target).endsWith(`/${link}`));
          if (matches.length === 1) candidates.push(matches[0]);
        }
        if (!candidates.some(candidate => fs.existsSync(candidate) || optionalTargets.has(candidate)))
          fail('active-link-missing', name, `Line ${index + 1}: missing instruction link ${link}.`);
      }
    });
  }
  const boundary = repositoryRoot ? path.resolve(repositoryRoot) : null;
  for (const launch of manifest.launchCases ?? []) {
    const repo = resolve(launch.repositoryRoot ?? launch.root ?? '.');
    const directory = resolve(launch.launchDirectory ?? launch.repositoryRoot ?? launch.root ?? '.');
    if (!repo || !directory || (boundary && repo !== boundary)) continue;
    if (!inside(repo, directory)) { fail('chain-boundary', launch.id, 'Launch directory is outside its repository boundary.'); continue; }
    const files = new Set();
    for (const name of launch.globalGuidance ?? []) { const file = resolve(name); if (file) files.add(file); }
    for (const name of globalGuidance) files.add(path.resolve(name));
    const ancestors = [];
    for (let current = directory; ; current = path.dirname(current)) {
      ancestors.unshift(current);
      if (current === repo) break;
    }
    for (const ancestor of ancestors) {
      const override = path.join(ancestor, 'AGENTS.override.md'), regular = path.join(ancestor, 'AGENTS.md');
      if (fs.existsSync(override)) files.add(override);
      else if (fs.existsSync(regular)) files.add(regular);
    }
    let bytes = 0;
    for (const file of files) {
      if (!fs.existsSync(file)) fail('chain-file-missing', launch.id, 'An explicitly supplied guidance file is missing.');
      else bytes += fs.statSync(file).size;
    }
    const maxBytes = launch.maxBytes ?? 65536;
    chains.push({ id: launch.id, bytes, maxBytes, files: [...files].map(file => inside(root, file) ? slash(path.relative(root, file)) : '<external-global-guidance>') });
    if (bytes > maxBytes) fail('chain-over-budget', launch.id, `Static ancestor chain is ${bytes} bytes; budget is ${maxBytes}.`);
  }
  return { errors, chains };
}

function main(args) {
  const options = { root: process.cwd(), phase: 'baseline', memoryRoots: {}, globalGuidance: [] };
  let manifestFile;
  for (let i = 0; i < args.length; i++) {
    const key = args[i], value = args[++i];
    if (!value) throw new Error(`Missing value for ${key}.`);
    if (key === '--phase') options.phase = value;
    else if (key === '--root') options.root = path.resolve(value);
    else if (key === '--repository-root') options.repositoryRoot = path.resolve(value);
    else if (key === '--manifest') manifestFile = path.resolve(value);
    else if (key === '--global-guidance') options.globalGuidance.push(path.resolve(value));
    else if (key === '--memory-root') {
      const split = value.indexOf('=');
      if (split < 1 || !['main', 'docs'].includes(value.slice(0, split))) throw new Error('Use --memory-root main=<path> or docs=<path>.');
      options.memoryRoots[value.slice(0, split)] = value.slice(split + 1);
    } else throw new Error(`Unknown argument ${key}.`);
  }
  manifestFile ??= path.join(options.root, 'Docs/AgentMigration/manifest.json');
  options.manifest = JSON.parse(fs.readFileSync(manifestFile, 'utf8'));
  const result = validate(options);
  for (const error of result.errors) console.error(`${error.file}: [${error.code}] ${error.message}`);
  for (const chain of result.chains) console.log(`${chain.id}: static ancestor guidance ${chain.bytes}/${chain.maxBytes} bytes.`);
  console.log(`${options.phase}: ${options.manifest.sources.length} sources; ${result.errors.length} errors. Static checks do not prove runtime Codex discovery.`);
  if (options.phase === 'baseline' && options.manifest.sources.some(s => s.kind === 'memory') && !Object.keys(options.memoryRoots).length)
    console.log('Private memory bytes were not opened; inventory count and digest format checked. Supply --memory-root to verify private acquisition.');
  process.exitCode = result.errors.length ? 1 : 0;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try { main(process.argv.slice(2)); }
  catch (error) { console.error(`validation: ${error.message}`); process.exitCode = 1; }
}
