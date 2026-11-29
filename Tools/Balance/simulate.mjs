import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const args = Object.fromEntries(process.argv.slice(2).map(arg => {
  const split = arg.indexOf('=');
  if (!arg.startsWith('--') || split < 3) throw Error('Use --name=value');
  return [arg.slice(2, split), arg.slice(split + 1)];
}));
const root = path.resolve(args.assets ?? fileURLToPath(new URL('../../Assets', import.meta.url)));
const count = Number(args.runs ?? 600);
const seed = Number(args.seed ?? 41391);
assert(Number.isSafeInteger(count) && count >= 1);
assert(Number.isSafeInteger(seed) && seed >= 0 && seed <= 0xffffffff);
const read = name => fs.readFileSync(path.join(root, name), 'utf8');
const field = (name, data) => {
  const found = data.match(new RegExp('<' + name + '>k__BackingField: (-?[0-9.]+)(?=\\r?$|\\s)', 'm'));
  assert(found, 'Missing field: ' + name);
  return Number(found[1]);
};
const refs = data => [...data.matchAll(/^\s*- \{fileID: 11400000, guid: ([a-f0-9]+),/gm)].map(m => m[1]);
const configs = '!Configs/';
function referencedAssets(group, list) {
  const directory = configs + group + '/';
  const assets = new Map(fs.readdirSync(path.join(root, directory))
    .filter(file => file.endsWith('.asset'))
    .map(file => [read(directory + file + '.meta').match(/^guid: (\w+)/m)[1], file]));
  const files = refs(read(directory + list)).map(guid => assets.get(guid));
  assert(files.length && files.every(Boolean), 'Unresolved reference in ' + list);
  return { directory, assets, files };
}

function loadConfig() {
  const scene = read('Scenes/SampleScene.unity');
  for (const [assignment, asset] of Object.entries({
    resourceConfig: 'ResourceConfig', levelsListConfig: 'Levels/LevelsListConfig',
    diceDataConfig: 'DiceDataConfig', tokenRewardConfig: 'TokenRewardConfig',
    initialCombinationsConfig: 'Combinations/InitialCombinationsConfig',
    charmsPoolConfig: 'Charms/_CharmsPoolConfig', diceUpgradeConfig: 'DiceUpgradeConfig'
  })) {
    const guid = read(configs + asset + '.asset.meta').match(/^guid: (\w+)/m)[1];
    assert.match(scene, new RegExp('_' + assignment + ': \\{fileID: 11400000, guid: ' + guid));
  }
  assert.match(scene, /_initialCharms: \[\]/);
  const comboAssets = referencedAssets('Combinations', 'InitialCombinationsConfig.asset');
  const combos = comboAssets.files.map(file => {
    const data = read(comboAssets.directory + file);
    const id = data.match(/<Id>k__BackingField: (\w+)/)[1];
    const type = data.match(/class: (\w+),/)[1];
    const base = field('BasePoints', data), mult = field('Multiplier', data), priority = field('Priority', data);
    assert.equal(field('DiceRefund', data), 0, 'Review unused DiceRefund before modeling it');
    const size = type === 'DumpRule' ? 0 : field('RequiredDiceCount', data);
    const frequency = type === 'FrequencyRule' ? field('RequiredFrequency', data) : null;
    const sum = type === 'SumRule' ? [field('Comparison', data), field('RequiredSum', data)] : null;
    return { id, file, type, base, mult, priority, size, frequency, sum };
  }).sort((a, b) => b.priority - a.priority);

  const levelAssets = referencedAssets('Levels', 'LevelsListConfig.asset');
  const levels = levelAssets.files.map(file => {
    const data = read(levelAssets.directory + file);
    const locks = refs(data).map(guid => combos.find(c => c.file === comboAssets.assets.get(guid))?.id);
    assert(locks.every(Boolean), 'Lock requires an inactive or missing combo');
    return { file, quota: field('ScoreQuota', data), reward: field('TokensReward', data), locks };
  });

  const charmAssets = referencedAssets('Charms', '_CharmsPoolConfig.asset');
  const charms = Object.fromEntries(charmAssets.files.map(file => [
    file.replace('.asset', ''),
    Object.fromEntries([...read(charmAssets.directory + file)
      .matchAll(/^  <(\w+)>k__BackingField: (-?[0-9.]+)\r?$/gm)].map(m => [m[1], Number(m[2])]))
  ]));
  assert.deepEqual(Object.keys(charms).sort(), Object.keys(charmRules).sort(), 'Review new or removed charms');
  const dice = read(configs + 'DiceDataConfig.asset');
  const faces = [...dice.matchAll(/<BaseValue>k__BackingField: (\d+)/g)].map(m => Number(m[1]));
  assert.equal(faces.length, 6);
  const config = (asset, key) => field(key, read(configs + asset + 'Config.asset'));
  const constant = (script, key) => {
    const found = read('Scripts/' + script + '.cs').match(new RegExp('int ' + key + ' (?:=|\\{ get; private set; \\} =) (\\d+)'));
    assert(found, 'Missing constant: ' + key);
    return Number(found[1]);
  };
  const spawn = read('Scripts/Dices/DiceSpawner.cs').match(/SpawnDices\(int count = (\d+)\)/);
  assert(spawn);
  return {
    levels, combos, charms, faces, diceCount: Number(spawn[1]),
    durability: field('MaxDurability', dice),
    throws: config('Resource', 'InitialDiceCount'), rerolls: config('Resource', 'RerollsPerRound'),
    minBonus: config('DiceUpgrade', 'MinBonus'), maxBonus: config('DiceUpgrade', 'MaxBonus'),
    upgradeBase: config('DiceUpgrade', 'BaseCost'), upgradeStep: config('DiceUpgrade', 'CostIncrease'),
    throwsPerToken: config('TokenReward', 'ThrowsPerToken'), rerollsPerToken: config('TokenReward', 'RerollsPerToken'),
    repair: constant('Managers/DiceRepairService', 'RepairCost'),
    reverse: constant('Charms/CharmsConveyorService', 'ReverseCost'),
    scrap: constant('Charms/CharmsConveyorService', 'ScrapReward'),
    slots: constant('Charms/CharmsService', 'MaxSlots'),
    matryoshkaDivisor: /int MultiplierDivisor = (\d+)/.exec(read('Scripts/Charms/Instances/MatryoshkaCharm.cs'))?.[1] - 0 || 1
  };
}

const charmRules = {
  Airbag:       { role: 'wear', condition: 'До 2 кубов: отменяет обычный урон' },
  BrokenMirror: { role: 'score', condition: 'За каждый куб с 1 прочностью: очки и ×' },
  CassetteTape: { role: 'score', condition: 'Underload: повторный × за каждый уровень повреждений выбранных кубов' },
  Domino:       { role: 'rule', condition: 'Sequence также из 4 кубов' },
  HeartShapedBox: { role: 'score', condition: 'Прибавка к множителю за каждый куб с неполной прочностью' },
  Hourglass:    { role: 'score', condition: '× при наличии и 1, и 6' },
  Jigsaw:       { role: 'rule', condition: 'Mono также из 4 кубов' },
  LuckyDime:    { role: 'both', condition: 'Очки и защита от обычного урона за каждую 1' },
  Matryoshka:   { role: 'score', condition: 'Triad / Quad / Singularity: часть суммы значений прибавляется к множителю' },
  Megaphone:    { role: 'score', condition: 'Overload: повторный × за каждую единицу сверх порога' },
  Metronome:    { role: 'score', condition: 'Однородная чётность: + к множителю за чётный куб или + очки за нечётный' },
  PictureOfYou: { role: 'score', condition: 'Финальный × при нуле перебросов' },
  Porcelain:    { role: 'both', condition: 'За целевое значение: + очки, × и немедленная деградация' },
  Prism:        { role: 'score', condition: '×, если все выбранные значения различны' },
  SafetyPin:    { role: 'wear', condition: 'Шанс отменить деградацию, восстановить прочность и снять старый уровень повреждения' },
  TeddyPicker:  { role: 'score', condition: '× за сдачу не более заданного числа кубов' },
  TuningFork:   { role: 'both', condition: 'Triad / Quad / Singularity: × и обычный урон только одному случайному кубу' },
  VelvetGlove:  { role: 'score', condition: '× при полной прочности и нулевом повреждении всех выбранных кубов' }
};
const cfg = loadConfig();
if (args.overrides) {
  const { levels = [], combos = {}, charms = {}, ...parameters } = JSON.parse(fs.readFileSync(args.overrides, 'utf8'));
  const updateNumbers = (target, changes) => {
    for (const [key, value] of Object.entries(changes)) {
      assert(typeof target[key] === 'number' && Number.isFinite(value) && value >= 0, 'Invalid override: ' + key);
      target[key] = value;
    }
  };
  updateNumbers(cfg, parameters);
  for (const [i, changes] of levels.entries()) updateNumbers(cfg.levels[i], changes ?? {});
  for (const [id, changes] of Object.entries(combos)) updateNumbers(cfg.combos.find(c => c.id === id), changes);
  for (const [name, changes] of Object.entries(charms)) updateNumbers(cfg.charms[name], changes);
}
const isSet = id => id === 'triad' || id === 'quad' || id === 'singularity';
const round = value => {
  const f = Math.fround(value);
  const lower = Math.floor(f);
  return f - lower === .5 ? lower + (lower % 2) : Math.round(f);
};
const rng = seed => () => {
  seed = (seed + 0x6D2B79F5) | 0;
  let a = Math.imul(seed ^ seed >>> 15, seed | 1);
  a ^= a + Math.imul(a ^ a >>> 7, a | 61);
  return ((a ^ a >>> 14) >>> 0) / 4294967296;
};
const bit = i => 1 << i;
const selection = Array.from({length: 1 << cfg.diceCount}, (_, mask) =>
  Array.from({length: cfg.diceCount}, (_, i) => i).filter(i => mask & bit(i)));

function makeClassifier(domino, jigsaw) {
  const comboCache = new Map();
  return values => {
    let key = values.length;
    for (const v of values) key += 8 ** v;
    const cached = comboCache.get(key);
    if (cached) return cached;
    const freq = new Array(7).fill(0);
    for (const value of values) freq[value]++;
    const n = values.length, sum = values.reduce((a, b) => a + b, 0);
    const combo = cfg.combos.find(c => {
      if (c.type === 'DumpRule') return true;
      if (freq[0] || (c.size !== n && !((domino && c.id === 'sequence' || jigsaw && c.id === 'mono') && n === 4))) return false;
      switch (c.type) {
        case 'FrequencyRule': return freq.includes(c.frequency);
        case 'SumRule': {
          const [op, threshold] = c.sum;
          return op === 0 ? sum >= threshold : op === 1 ? sum <= threshold : sum === threshold;
        }
        case 'FullHouseRule': return freq.includes(3) && freq.includes(2);
        case 'TwoDupletsRule': return freq.filter(x => x >= 2).length === 2;
        case 'MonoRule': return freq[2] + freq[4] + freq[6] === 0 || freq[1] + freq[3] + freq[5] === 0;
        case 'SequenceRule': return freq.lastIndexOf(1) - freq.indexOf(1) === n - 1 && freq.filter(x => x === 1).length === n;
        default: throw Error('Unmodeled rule: ' + c.type);
      }
    });
    const result = { combo, sum };
    comboCache.set(key, result);
    return result;
  };
}
const classify = Array.from({length: 4}, (_, i) => makeClassifier(i & 1, i & 2));

function score(ids, state, remaining, build, tally) {
  const values = ids.map(i => Math.max(0, cfg.faces[state.face[i]] - state.damage[i]));
  const {combo, sum} = classify[build.rule](values);
  let points = combo.base + sum;
  let mult = combo.mult;
  for (const i of ids) points += state.upgrades[i][state.face[i]];
  const trigger = (name, add = 0, plus = 0, times = 1) => {
    points += add;
    mult += plus;
    if (times > 1) mult = round(mult * Math.fround(times));
    if (tally) tally[name] = (tally[name] ?? 0) + 1;
  };
  if (build.rule && tally && ((combo.id === 'sequence' && ids.length === 4) || (combo.id === 'mono' && ids.length === 4))) {
    trigger(combo.id === 'sequence' ? 'Domino' : 'Jigsaw');
  }
  for (let j = 0; j < ids.length; j++) {
    const i = ids[j], v = values[j];
    for (const name of build.perDie) {
      const c = cfg.charms[name];
      switch (name) {
        case 'BrokenMirror': if (state.hp[i] === 1) trigger(name, c.BonusPoints, 0, c.XMultiplier); break;
        case 'HeartShapedBox': if (state.hp[i] < cfg.durability) trigger(name, 0, c.BonusMultiplier); break;
        case 'LuckyDime': if (v === c.ImmuneValue) trigger(name, c.BonusPoints); break;
        case 'Metronome': if (values.every(x => x % 2 === v % 2)) {
          trigger(name, v % 2 ? c.OddBonusPoints : 0, v % 2 ? 0 : c.EvenBonusMultiplier);
        } break;
        case 'Porcelain': if (v === c.TargetValue) trigger(name, c.BonusPoints, 0, c.XMultiplier); break;
      }
    }
  }
  for (const name of build.perCombo) {
    const c = cfg.charms[name];
    switch (name) {
      case 'CassetteTape': if (combo.id === 'underload') {
        repeat(ids.reduce((a, i) => a + state.damage[i], 0), () => trigger(name, 0, 0, c.XMultiplierPerStep));
      } break;
      case 'Hourglass': if (values.includes(1) && values.includes(6)) trigger(name, 0, 0, c.XMultiplier); break;
      case 'Matryoshka': if (isSet(combo.id)) trigger(name, 0, Math.floor(values[0] * ids.length / cfg.matryoshkaDivisor)); break;
      case 'Megaphone': if (combo.id === 'overload') {
        repeat(sum - c.SumThreshold, () => trigger(name, 0, 0, c.XMultiplierPerStep));
      } break;
      case 'Prism': if (new Set(values).size === ids.length) trigger(name, 0, 0, c.XMultiplier); break;
      case 'TeddyPicker': if (ids.length <= c.MaxDicesThreshold) trigger(name, 0, 0, c.XMultiplier); break;
      case 'TuningFork': if (isSet(combo.id)) trigger(name, 0, 0, c.XMultiplier); break;
      case 'VelvetGlove': if (ids.every(i => state.hp[i] === cfg.durability && state.damage[i] === 0)) {
        trigger(name, 0, 0, c.XMultiplier);
      } break;
    }
  }
  if (remaining === 0 && build.set.has('PictureOfYou')) trigger('PictureOfYou', 0, 0, cfg.charms.PictureOfYou.XMultiplier);
  return { combo, values, points, mult, total: points * mult };
}

function repeat(n, fn) { for (let i = 0; i < n; i++) fn(i); }
function buildOf(names = []) {
  return {
    list: names, set: new Set(names), rule: Number(names.includes('Domino')) + 2 * Number(names.includes('Jigsaw')),
    perDie: names.filter(n => ['BrokenMirror', 'HeartShapedBox', 'LuckyDime', 'Metronome', 'Porcelain'].includes(n)),
    perCombo: names.filter(n => ['CassetteTape', 'Hourglass', 'Matryoshka', 'Megaphone', 'Prism', 'TeddyPicker', 'TuningFork', 'VelvetGlove'].includes(n))
  };
}

function fresh() {
  return {
    face: new Array(cfg.diceCount).fill(0), hp: new Array(cfg.diceCount).fill(cfg.durability),
    damage: new Array(cfg.diceCount).fill(0), upgrades: Array.from({length: cfg.diceCount}, () => new Array(6).fill(0)),
    upgradeCount: new Array(cfg.diceCount).fill(0), tokens: 0, build: buildOf()
  };
}
const roll = (state, mask, draws) => {
  for (const i of selection[mask]) state.face[i] = Math.floor(draws[i] * 6);
};
const sum = values => values.reduce((a, b) => a + b, 0);
const all = (1 << cfg.diceCount) - 1;
const draw = random => Array.from({length: cfg.diceCount}, random);
function best(state, active, rerolls, build, lock, policy, throws, deficit) {
  let top;
  for (let mask = active; mask > 0; mask = (mask - 1) & active) {
    const ids = selection[mask];
    const result = score(ids, state, rerolls, build);
    if (lock && result.combo.id !== lock) continue;
    const value = lock
      ? (throws > 0 ? -ids.length : 0)
      : result.total >= deficit ? deficit - .01 * ids.length
      : (policy === 'economy' && (throws > 0 || build.set.has('TeddyPicker')))
        ? result.total / ids.length ** .68 : result.total;
    if (!top || value > top.value) top = { ...result, mask, value };
  }
  return top;
}

function targets(state, active, top, lock, build) {
  const ids = selection[active], v = i => Math.max(0, cfg.faces[state.face[i]] - state.damage[i]);
  const keep = predicate => ids.reduce((mask, i) => predicate(v(i)) ? mask | bit(i) : mask, 0);
  const candidates = new Set([0]);
  if (top) candidates.add(top.mask);
  if (lock === 'opposites') {
    for (const i of ids) if (v(i) > 0) candidates.add(bit(i));
  } else {
    const groups = new Map();
    for (const i of ids) if (v(i) > 0) groups.set(v(i), (groups.get(v(i)) ?? 0) | bit(i));
    const ranked = [...groups].sort((a, b) => selection[b[1]].length - selection[a[1]].length || b[0] - a[0]);
    if (ranked.length) candidates.add(ranked[0][1]);
    if (!lock) {
      if (ranked.length > 1) candidates.add(ranked[0][1] | ranked[1][1]);
      candidates.add(keep(x => x >= 5));
      candidates.add(keep(x => x > 0 && x <= 2));
      if (build.set.has('Metronome') || build.set.has('Jigsaw')) {
        candidates.add(keep(x => x > 0 && x % 2 === 0));
        candidates.add(keep(x => x % 2 === 1));
      }
      for (const start of [1, 2, 3]) {
        const end = start + (build.set.has('Domino') ? 3 : 4);
        let kept = 0;
        for (const [value, mask] of groups) if (value >= start && value <= end) kept |= (mask & -mask);
        candidates.add(kept);
      }
    }
  }
  return [...candidates].map(mask => active & ~mask).filter(Boolean);
}

const probes = Array.from({length: 4}, (_, phase) => Array.from({length: 8}, (_, j) => draw(rng(279 + phase * 128 + j))));
function chooseReroll(state, active, top, lock, build, policy, rerolls, throws, deficit, turn) {
  if (rerolls === 0 || top?.total >= deficit || lock && top) return 0;
  if (!lock && policy === 'basic') {
    if (rerolls !== cfg.rerolls || (top?.total ?? 0) >= 220) return 0;
    return active & ~(top?.mask ?? 0) || active;
  }
  const old = [...state.face];
  const samples = probes[turn % probes.length];
  let bestMask = 0;
  let bestValue = lock ? .12 : (top?.value ?? 0) + (policy === 'economy' ? 18 : 45) * Math.max(1, (throws / 3 + 1) / rerolls);
  if (!lock && build.set.has('PictureOfYou') && rerolls === 1) bestValue *= .87;
  // Evaluate every possible reroll subset using the current build's score.
  // This covers charm-specific targets without prescribing one target per charm.
  for (let mask = active; mask > 0; mask = (mask - 1) & active) {
    let value = 0;
    for (const draws of samples) {
      roll(state, mask, draws);
      const next = best(state, active, rerolls - 1, build, lock, policy, throws, deficit);
      value += lock ? Number(!!next) : next.value;
    }
    for (const i of selection[mask]) state.face[i] = old[i];
    value /= samples.length;
    if (value > bestValue) { bestMask = mask; bestValue = value; }
  }
  return bestMask;
}

function wear(state, ids, result, forced, stats, draws) {
  const names = state.build.set;
  const fork = !forced && names.has('TuningFork') && isSet(result.combo.id);
  const target = fork ? ids[Math.floor(draws[0] * ids.length)] : -1;
  for (let j = 0; j < ids.length; j++) {
    const i = ids[j], value = forced ? null : result.values[j];
    const porcelain = !forced && names.has('Porcelain') && value === cfg.charms.Porcelain.TargetValue;
    if (!forced && !porcelain) {
      if (fork && i !== target) { stats.prevented++; continue; }
      if (names.has('Airbag') && ids.length <= cfg.charms.Airbag.MaxDicesThreshold ||
          names.has('LuckyDime') && value === cfg.charms.LuckyDime.ImmuneValue) { stats.prevented++; continue; }
      stats.hits++;
      if (state.hp[i] > 1) { state.hp[i]--; continue; }
    }
    if (names.has('SafetyPin') && draws[i + 1] <= cfg.charms.SafetyPin.SaveChance) {
      stats.prevented++;
      stats.saves++;
      state.hp[i] = cfg.durability;
      state.damage[i] = Math.max(0, state.damage[i] - 1);
    } else {
      stats.degrades++;
      state.damage[i]++;
      if (!forced) state.hp[i] = cfg.durability;
    }
  }
}

function level(state, settings, policy, levelSeed, quota = settings.quota) {
  const random = rng(levelSeed);
  const stats = {score: 0, hits: 0, degrades: 0, prevented: 0, saves: 0, forced: 0, turns: 0, combinations: {}, triggers: {}};
  const lockDraw = random();
  let lock = settings.locks[Math.floor(lockDraw * settings.locks.length)];
  let active = all;
  let throws = cfg.throws - cfg.diceCount, rerolls = cfg.rerolls, rolls = 0;
  roll(state, active, draw(random));
  while (active && stats.score < quota) {
    const attempt = best(state, active, rerolls, state.build, lock, policy, throws, quota - stats.score);
    // Use at most two rerolls on a lock before paying the forced-open cost.
    let reroll = !lock || rolls < 2
      ? chooseReroll(state, active, attempt, lock, state.build, policy, rerolls, throws, quota - stats.score, stats.turns + rerolls)
      : 0;
    if (lock && !attempt && !reroll && rolls === 0 && rerolls > 0) reroll = active;
    if (reroll) {
      roll(state, reroll, draw(random));
      rerolls--;
      if (lock) rolls++;
      continue;
    }
    const mask = attempt?.mask ?? active;
    const ids = selection[mask];
    stats.turns++;
    const damageDraws = Array.from({length: cfg.diceCount + 1}, random);
    if (lock) {
      if (!attempt) { assert.equal(mask, all); stats.forced++; wear(state, ids, null, true, stats, damageDraws); }
      lock = null;
    } else {
      const result = score(ids, state, rerolls, state.build, stats.triggers);
      stats.combinations[result.combo.id] = (stats.combinations[result.combo.id] ?? 0) + 1;
      stats.score += result.total;
      wear(state, ids, result, false, stats, damageDraws);
    }
    if (stats.score >= quota) break;
    const next = ids.slice(0, throws);
    throws -= next.length;
    const pending = next.reduce((m, i) => m | bit(i), 0);
    roll(state, pending, draw(random));
    active = (active & ~mask) | pending;
  }
  const won = stats.score >= quota;
  return { ...stats, won, damage: sum(state.damage), hp: sum(state.hp), throws, rerolls,
    reward: won ? settings.reward + Math.floor(throws / cfg.throwsPerToken) + Math.floor(rerolls / cfg.rerollsPerToken) : 0 };
}

const draftRank = ['Matryoshka', 'Porcelain', 'Metronome', 'PictureOfYou', 'HeartShapedBox', 'BrokenMirror',
  'TeddyPicker', 'Domino', 'VelvetGlove', 'Prism', 'TuningFork', 'CassetteTape', 'Jigsaw', 'LuckyDime',
  'Hourglass', 'SafetyPin', 'Megaphone', 'Airbag'];

function shop(state, style, random) {
  const budget = {repair: 0, upgrade: 0, reverse: 0, scrap: 0};
  if (style === 'skip') return budget;
  const names = [...state.build.list];
  const available = Object.keys(cfg.charms).filter(n => !names.includes(n));
  const offers = Array.from({length: 3}, () => available.splice(Math.floor(random() * available.length), 1)[0]);
  const low = style === 'small' ? ['TeddyPicker', 'Airbag', 'Metronome', 'LuckyDime', 'Prism']
    : style === 'wear' ? ['BrokenMirror', 'HeartShapedBox', 'CassetteTape', 'SafetyPin', 'TuningFork'] : [];
  const rank = name => low.includes(name) ? low.indexOf(name) - low.length : draftRank.indexOf(name);
  const want = style === 'repair' ? null : [...offers].sort((a, b) => rank(a) - rank(b))[0];
  // Sequential inspection sees all three; moving back costs one token per step.
  const reverse = want ? (2 - offers.indexOf(want)) * cfg.reverse : 0;
  const worst = names.reduce((selected, n, i) => selected === -1 || rank(n) > rank(names[selected]) ? i : selected, -1);
  if (want && state.tokens >= reverse && (names.length < cfg.slots || rank(want) < rank(names[worst]))) {
    state.tokens -= reverse;
    budget.reverse = reverse;
    if (names.length >= cfg.slots) names.splice(worst, 1);
    names.push(want);
    state.build = buildOf(names);
  } else {
    budget.scrap = cfg.scrap;
    state.tokens += cfg.scrap;
  }
  if (style === 'neglect') return budget;
  const weakest = () => state.damage.map((damage, i) => ({ damage, i }))
    .sort((a, b) => b.damage - a.damage || state.hp[a.i] - state.hp[b.i])
    .find(({damage, i}) => damage > (style === 'wear' && i < 2 ? 1 : 0) ||
      state.hp[i] <= 1 && (style !== 'wear' || i >= 2 || damage >= 1));
  let die;
  while ((die = weakest()) && state.tokens >= cfg.repair) {
    state.tokens -= cfg.repair;
    budget.repair += cfg.repair;
    state.hp[die.i] = cfg.durability;
    state.damage[die.i] = Math.max(0, die.damage - 1);
  }
  const i = state.upgradeCount.indexOf(Math.min(...state.upgradeCount));
  const cost = cfg.upgradeBase + state.upgradeCount[i] * cfg.upgradeStep;
  if (style !== 'repair' && state.tokens >= cost + 1) {
    state.tokens -= cost;
    budget.upgrade = cost;
    const mean = (cfg.minBonus + cfg.maxBonus) / 2;
    const deviation = (cfg.maxBonus - cfg.minBonus) / 6;
    const normal = Math.sqrt(-2 * Math.log(Math.max(random(), .0001))) * Math.cos(2 * Math.PI * random());
    const bonus = Math.max(cfg.minBonus, Math.min(cfg.maxBonus, round(mean + normal * deviation)));
    state.upgrades[i][cfg.faces.indexOf(style === 'small' ? 1 : 6)] += bonus;
    state.upgradeCount[i]++;
  }
  return budget;
}

function quantile(values, p) {
  if (!values.length) return null;
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.floor((sorted.length - 1) * p)];
}
function mean(values) { return values.length ? sum(values) / values.length : null; }
const dist = values => ({min: quantile(values, 0), p10: quantile(values, .10),
  p50: quantile(values, .50), p90: quantile(values, .90), max: quantile(values, 1), mean: mean(values)});
const combine = (rows, prop) => Object.fromEntries(Object.keys(prop === 'combinations'
  ? Object.fromEntries(cfg.combos.map(c => [c.id, 0]))
  : cfg.charms).map(key => [key, sum(rows.map(row => row[prop][key] ?? 0))]));
const offset = (i, salt = 0) => (seed + Math.imul(i + 1, 100003) + Math.imul(salt, 290011)) >>> 0;

function opening() {
  const state = fresh(), byCombo = {};
  for (const c of cfg.combos) byCombo[c.id] = {available: 0, picked: 0, min: Infinity, max: -Infinity};
  repeat(6 ** cfg.diceCount, n => {
    state.face = state.face.map((_, i) => Math.floor(n / 6 ** i) % 6);
    const seen = new Set();
    for (let mask = 1; mask <= all; mask++) {
      const result = score(selection[mask], state, cfg.rerolls, state.build);
      const entry = byCombo[result.combo.id];
      entry.min = Math.min(entry.min, result.total);
      entry.max = Math.max(entry.max, result.total);
      seen.add(result.combo.id);
    }
    for (const c of seen) byCombo[c].available++;
    byCombo[best(state, all, cfg.rerolls, state.build, null, 'target', cfg.throws, Infinity).combo.id].picked++;
  });
  assert.equal(sum(Object.values(byCombo).map(c => c.picked)), 6 ** cfg.diceCount);
  return byCombo;
}

function standalone(policy, damage, upgrade = 0, names = [], n = count) {
  const rows = Array.from({length: n}, (_, i) => {
    const state = fresh();
    state.damage.fill(damage);
    if (upgrade) state.upgrades[0][cfg.faces.indexOf(6)] = upgrade;
    state.build = buildOf(names);
    // A full budget on the sixth level's lock is covered by campaign checks.
    const row = level(state, {quota: Infinity, locks: [], reward: 0}, policy, offset(i), Infinity);
    return row;
  });
  return {
    scores: dist(rows.map(r => r.score)), damage: mean(rows.map(r => r.damage)),
    hits: mean(rows.map(r => r.hits)), degrades: mean(rows.map(r => r.degrades)),
    prevented: mean(rows.map(r => r.prevented)), saves: mean(rows.map(r => r.saves)),
    rerollsUsed: cfg.rerolls - mean(rows.map(r => r.rerolls)),
    turns: sum(rows.map(r => sum(Object.values(r.combinations)))),
    combinations: combine(rows, 'combinations'), triggers: combine(rows, 'triggers')
  };
}

function campaign(policy, style) {
  const byLevel = cfg.levels.map(() => []);
  const losses = Array(cfg.levels.length).fill(0);
  let wins = 0;
  repeat(count, i => {
    const state = fresh();
    for (const [j, settings] of cfg.levels.entries()) {
      const row = level(state, settings, policy, offset(i, 2 + j));
      row.names = state.build.list;
      row.margin = row.score - settings.quota;
      state.tokens += row.reward;
      row.workshop = row.won && j < cfg.levels.length - 1
        ? shop(state, style, rng(offset(i, 25 + j))) : {repair: 0, upgrade: 0, reverse: 0, scrap: 0};
      row.tokens = state.tokens;
      row.damageAfterShop = sum(state.damage);
      byLevel[j].push(row);
      if (!row.won) { losses[j]++; break; }
      if (j === cfg.levels.length - 1) wins++;
    }
  });
  assert.equal(sum(losses) + wins, count);
  return {
    policy, style, wins, losses, levels: byLevel.map(rows => {
      const cleared = rows.filter(r => r.won);
      const offerings = Object.fromEntries(Object.keys(cfg.charms).map(name => [name, rows.filter(row => row.names.includes(name)).length]));
      return {attempts: rows.length, cleared: cleared.length, margins: dist(rows.map(r => r.margin)),
        damage: mean(rows.map(r => r.damage)), damageAfterShop: mean(cleared.map(r => r.damageAfterShop)),
        hits: mean(rows.map(r => r.hits)), degrades: mean(rows.map(r => r.degrades)), forced: mean(rows.map(r => r.forced)),
        reward: mean(cleared.map(r => r.reward)), tokens: mean(cleared.map(r => r.tokens)),
        repair: mean(cleared.map(r => r.workshop.repair)), upgrade: mean(cleared.map(r => r.workshop.upgrade)),
        reverse: mean(cleared.map(r => r.workshop.reverse)), scrap: mean(cleared.map(r => r.workshop.scrap)), offerings};
    })
  };
}

function verify() {
  const combos = classify[0];
  assert.equal(combos([1, 2, 3, 4, 5]).combo.id, 'sequence');
  assert.equal(combos([0, 1, 2, 3, 4]).combo.id, 'dump');
  assert.equal(combos([6, 6, 6, 5, 5]).combo.id, 'fullpack');
  assert.equal(combos([1, 1, 1, 1, 1]).combo.id, 'singularity');
  assert.equal(classify[1]([1, 2, 3, 4]).combo.id, 'sequence');
  assert.equal(classify[2]([2, 2, 4, 6]).combo.id, 'mono');
  assert.equal(round(2.5), 2);
  assert.equal(round(3.5), 4);
  const upgraded = fresh();
  upgraded.face = [0, 0, 0, 0, 0];
  const before = score(selection[all], upgraded, 0, upgraded.build);
  upgraded.upgrades[0][0] = 10;
  assert.equal(score(selection[all], upgraded, 0, upgraded.build).total - before.total, 10 * before.mult);
  const stress = fresh();
  const stats = {hits: 0, degrades: 0, prevented: 0};
  wear(stress, selection[all], null, true, stats, []);
  assert(stress.damage.every(d => d === 1) && stress.hp.every(hp => hp === cfg.durability));
  assert.equal(stats.degrades, cfg.diceCount);
}
verify();

const combos = opening();
const scenarios = [
  ['basic', 0, 0], ['target', 0, 0], ['economy', 0, 0], ['target', 1, 0], ['target', 2, 0],
  ['target', 0, cfg.minBonus], ['target', 0, (cfg.minBonus + cfg.maxBonus) / 2], ['target', 0, cfg.maxBonus]
].map(([policy, startDamage, upgrade]) => ({policy, startDamage, upgrade, ...standalone(policy, startDamage, upgrade)}));
const cases = [
  ['fresh', 0, []], ['worn', 1, []],
  ...Object.keys(cfg.charms).flatMap(name => [[name, 0, [name]], [name, 1, [name]]]),
  ['TeddyPicker + Airbag', 0, ['TeddyPicker', 'Airbag']],
  ['Metronome + Jigsaw', 0, ['Metronome', 'Jigsaw']],
  ['Matryoshka + TuningFork', 0, ['Matryoshka', 'TuningFork']],
  ['Porcelain + SafetyPin', 0, ['Porcelain', 'SafetyPin']],
  ['BrokenMirror + HeartShapedBox', 0, ['BrokenMirror', 'HeartShapedBox']],
  ['HeartShapedBox + BrokenMirror', 0, ['HeartShapedBox', 'BrokenMirror']],
  ['Domino + Prism', 0, ['Domino', 'Prism']],
  ['CassetteTape + PictureOfYou', 1, ['CassetteTape', 'PictureOfYou']]
];
const charmRuns = Math.max(1, Math.ceil(count / 4));
const effects = cases.map(([name, startDamage, names]) => ({
  name, startDamage, names, ...standalone(names.includes('TeddyPicker') ? 'economy' : 'target', startDamage, 0, names, charmRuns)
}));
effects.push(...[0, 1].map(startDamage => ({
  name: 'economy', startDamage, names: [], ...standalone('economy', startDamage, 0, [], charmRuns)
})));
const campaigns = [
  ['basic', 'standard'], ['target', 'skip'], ['target', 'repair'], ['target', 'standard'],
  ['target', 'neglect'], ['economy', 'small'], ['target', 'wear']
].map(([policy, style]) => campaign(policy, style));
const output = { config: cfg, charmRules, runs: count, seed, charmRuns, openingCases: 6 ** cfg.diceCount,
  combos, scenarios, effects, campaigns };
const json = JSON.stringify(output, null, 2);
if (args.output) fs.writeFileSync(args.output, json + '\n');
else console.log(json);
