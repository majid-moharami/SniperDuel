// Runs the compiled Nakama module (build/index.js) against a mock runtime and plays scripted matches.
// Usage: npm test   (builds first). No Docker or Nakama needed.
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const assert = require('assert');

const OP = { STATE_SYNC: 1, PLAYER_MOVE: 2, AIM_UPDATE: 3, SHOT_FIRED: 4, SHOT_RESULT: 5, WALL_IMPACT: 6, BARREL_EXPLODE: 7, CHUNK_TRANSFORM: 8, CHUNK_SETTLED: 9, TURN_TIMEOUT: 10, MATCH_OVER: 11, BOT_SHOT: 12, BOT_SHOT_REPORT: 13, USE_GADGET: 14, GADGET_EVENT: 15, PROP_STATE: 16 };
const AIMING = 'AIMING_SHOOTING_PHASE', HIDING = 'HIDING_PHASE', RESOLVE = 'RESOLVE_SHOT';

function loadModule() {
    const code = fs.readFileSync(path.join(__dirname, '..', 'build', 'index.js'), 'utf8');
    const sandbox = { console: console };
    vm.createContext(sandbox);
    vm.runInContext(code, sandbox, { filename: 'index.js' });
    return sandbox;
}

function fmt(f, args) { let i = 0; return String(f).replace(/%[sd]/g, () => String(args[i++])); }
const logger = {
    info: (f, ...a) => process.env.VERBOSE && console.log('  [info] ' + fmt(f, a)),
    warn: (f, ...a) => console.log('  [warn] ' + fmt(f, a)),
    error: (f, ...a) => console.log('  [error] ' + fmt(f, a)),
    debug: () => {},
};

function mockNk() {
    const storage = {};      // 'user/key' -> { value, version }
    const wallets = {};
    const leaderboard = {};
    const names = {};
    let versionCounter = 0;
    const clone = (v) => JSON.parse(JSON.stringify(v));
    // Same rules as Nakama: no version = overwrite, '*' = must not exist, anything else = must match.
    const checkVersion = (w) => {
        const old = storage[w.userId + '/' + w.key];
        if (w.version === '*' ? old : (w.version && (!old || old.version !== w.version))) throw new Error('storage version check failed');
    };
    const store = (w) => { storage[w.userId + '/' + w.key] = { value: clone(w.value), version: 'v' + (++versionCounter) }; };
    const nk = {
        storage, wallets, leaderboard, names,
        beforeCommit: null,      // runs once, just before the next multiUpdate: a racing request
        commits: 0,
        binaryToString: (b) => Buffer.from(b).toString('utf8'),
        storageRead: (keys) => keys.filter(k => storage[k.userId + '/' + k.key]).map(k => ({ key: k.key, collection: k.collection, userId: k.userId, version: storage[k.userId + '/' + k.key].version, value: clone(storage[k.userId + '/' + k.key].value) })),
        storageWrite: (writes) => { writes.forEach(checkVersion); writes.forEach(store); },
        multiUpdate: (accounts, writes, deletes, walletUpdates) => {
            const race = nk.beforeCommit;
            nk.beforeCommit = null;
            if (race) race();
            writes.forEach(checkVersion);
            const wallet = walletUpdates.map(u => Object.keys(u.changeset).map(k => ((wallets[u.userId] || {})[k] || 0) + u.changeset[k]));
            if (wallet.some(w => w.some(v => v < 0))) throw new Error('wallet update rejected negative value');
            writes.forEach(store);
            walletUpdates.forEach(u => nk.walletUpdate(u.userId, u.changeset));
            nk.commits++;
        },
        accountGetId: (id) => ({ user: { userId: id, username: id, displayName: names[id] || '' }, wallet: wallets[id] || {} }),
        accountUpdateId: (id, username, displayName) => { names[id] = displayName; },
        usersGetId: (ids) => ids.map(id => ({ userId: id, username: id, displayName: names[id] || '' })),
        leaderboardRecordsList: (lb, owners, limit) => {
            const all = Object.keys(leaderboard).filter(k => k.startsWith(lb + '/'))
                .map(k => ({ ownerId: k.slice(lb.length + 1), username: k.slice(lb.length + 1), score: leaderboard[k] }))
                .sort((a, b) => b.score - a.score);
            all.forEach((r, i) => { r.rank = i + 1; });
            return { records: all.slice(0, limit), ownerRecords: all.filter(r => owners.includes(r.ownerId)) };
        },
        walletUpdate: (id, cs) => {
            const w = wallets[id] = wallets[id] || {};
            for (const k in cs) { const v = (w[k] || 0) + cs[k]; if (v < 0) throw new Error('negative'); w[k] = v; }
        },
        leaderboardCreate: () => {},
        leaderboardRecordWrite: (lb, id, name, score, sub, meta, op) => { leaderboard[lb + '/' + id] = op === 'increment' ? (leaderboard[lb + '/' + id] || 0) + score : score; },
        matchCreate: () => 'match.' + Math.random().toString(36).slice(2),
    };
    return nk;
}

function presence(userId) { return { userId, sessionId: 's-' + userId, username: userId, node: 'n' }; }

class Harness {
    constructor(mod, params) {
        this.m = mod;
        this.nk = mockNk();
        this.sent = [];
        this.dispatcher = {
            broadcastMessage: (op, data, presences) => {
                const to = presences ? presences.map(p => p.userId) : ['*'];
                this.sent.push({ op, data: JSON.parse(data), to });
            },
            matchLabelUpdate: () => {},
        };
        this.ctx = { matchId: 'match.test', node: 'n' };
        const init = mod.matchInit(this.ctx, logger, this.nk, Object.assign({ arenaId: 'rooftop' }, params));
        this.state = init.state;
        this.tick = 0;
        this.inbox = [];
        this.alive = true;
    }
    tryJoin(userId) { return this.m.matchJoinAttempt(this.ctx, logger, this.nk, this.dispatcher, this.tick, this.state, presence(userId), {}).accept; }
    join(userId) { this.state = this.m.matchJoin(this.ctx, logger, this.nk, this.dispatcher, this.tick, this.state, [presence(userId)]).state; }
    leave(userId) { this.state = this.m.matchLeave(this.ctx, logger, this.nk, this.dispatcher, this.tick, this.state, [presence(userId)]).state; }
    send(userId, op, payload) { this.inbox.push({ sender: presence(userId), opCode: op, data: Buffer.from(JSON.stringify(payload)), reliable: true, persistence: false, status: '', receiveTimeMs: 0 }); }
    step(n = 1) {
        for (let i = 0; i < n && this.alive; i++) {
            const msgs = this.inbox; this.inbox = [];
            const r = this.m.matchLoop(this.ctx, logger, this.nk, this.dispatcher, ++this.tick, this.state, msgs);
            if (r === null) this.alive = false; else this.state = r.state;
        }
    }
    until(pred, maxTicks = 600) { for (let i = 0; i < maxTicks && this.alive; i++) { if (pred()) return true; this.step(); } return pred(); }
    of(op) { return this.sent.filter(s => s.op === op); }
    last(op) { const a = this.of(op); return a[a.length - 1]; }
    lastTo(op, userId) { const a = this.of(op).filter(s => s.to.includes(userId)); return a[a.length - 1]; }
    get shooter() { return this.state.players[this.state.shooterId]; }
    get defender() { return this.state.players[this.state.defenderId]; }
    /** Sends and processes a gadget request, returns the first GADGET_EVENT it caused. */
    gadget(user, gadget, x, z = 17) {
        const from = this.sent.length;
        this.send(user.userId, OP.USE_GADGET, { gadget, x, z: this.defender && this.defender.side === 0 ? -z : z });
        this.step();
        return this.sent.slice(from).find(s => s.op === OP.GADGET_EVENT);
    }
    /** `z` is the distance from the middle of the arena; 17 is open floor in every arena. */
    move(x, stance = 'STAND', z = 17) { const d = this.defender; this.send(d.userId, OP.PLAYER_MOVE, { x, z: d.side === 0 ? -z : z, stance }); this.step(); }
    shoot(payload) { this.send(this.shooter.userId, OP.SHOT_FIRED, payload); this.step(); return this.last(OP.SHOT_RESULT).data; }
    shootDefender(hitType) { const d = this.defender; return this.shoot(hitOn(d, hitType)); }
}

/** A PvP match with both players in, advanced to the first aiming phase. */
function duel(params, phase = AIMING) {
    const h = new Harness(mod, params || {});
    h.join('u1'); h.join('u2');
    assert(h.until(() => h.state.phase === phase), 'reaches ' + phase);
    return h;
}

function sideZ(side) { return side === 0 ? -14.5 : 14.5; }
const wallShot = (id, at) => ({ hitType: 'MISS', pierced: [{ kind: 'WALL', id, localHit: at }] });
const propShot = (id) => ({ hitType: 'MISS', pierced: [{ kind: 'PROP', id }] });
/** Aims the coming hit at where the player really is. */
const hitOn = (p, hitType, pierced) => ({ hitType, targetId: p.userId, worldHit: [p.x, 1.2, p.z], pierced });

let passed = 0;
function test(name, fn) {
    try { fn(); passed++; console.log('  ok   ' + name); }
    catch (e) { console.log('  FAIL ' + name + '\n       ' + (e && e.stack || e)); process.exitCode = 1; }
}

const mod = loadModule();
const DAY_MS = 86400000;
const sandboxDate = vm.runInContext('Date', mod);
const sandboxMath = vm.runInContext('Math', mod);
const realRandom = sandboxMath.random;
function setDay(day) { sandboxDate.now = () => day * DAY_MS + 1000; }
/** RPC call as `userId`; returns the parsed answer. */
function rpc(nk, name, payload, userId = 'p1') { return JSON.parse(mod[name]({ userId }, logger, nk, payload ? JSON.stringify(payload) : '')); }
function newPlayer(nk, wallet, userId = 'p1') {
    mod.afterAuthenticateDevice({ userId }, logger, nk, { created: true }, {});
    nk.wallets[userId] = Object.assign({ coins: 0, gems: 0 }, wallet);
}
function seed(nk, key, value, userId = 'p1') { nk.storageWrite([{ userId, key, value }]); }
const NO_STATS = { shots: 0, hits: 0, headshots: 0, damage: 0, coverBroken: 0 };
function reward(nk, won, stats, vsBot = false, userId = 'p1') { return mod.grantMatchRewards(nk, logger, userId, userId, won, vsBot, Object.assign({}, NO_STATS, stats), 'm'); }
const fails = (message) => (e) => { assert.strictEqual(e.message, message); return true; };
/** Values made inside the vm have foreign prototypes; compare plain copies. */
const same = (actual, expected, msg) => assert.deepStrictEqual(JSON.parse(JSON.stringify(actual)), expected, msg);

console.log('Sniper Duel server simulation');

test('InitModule registers match, hooks and RPCs', () => {
    const reg = { rpcs: [], match: null };
    const init = {
        registerMatch: (n) => { reg.match = n; }, registerMatchmakerMatched: () => {}, registerRpc: (id) => reg.rpcs.push(id),
        registerAfterAuthenticateDevice: () => {},
    };
    mod.InitModule({ node: 'n' }, logger, mockNk(), init);
    assert.strictEqual(reg.match, 'sniper_duel');
    for (const id of ['create_bot_match', 'get_profile', 'equip_loadout', 'buy_weapon', 'upgrade_weapon', 'buy_hero', 'buy_skin', 'claim_daily', 'claim_mission', 'set_name', 'get_leaderboard', 'buy_outfit', 'wear_outfit', 'buy_gear', 'wear_gear', 'set_profile']) assert(reg.rpcs.includes(id), id);
});

test('PvP: invite-only join, full sync, phases, damage and KO', () => {
    const h = new Harness(mod, { expected: 'u1,u2' });
    assert.strictEqual(h.tryJoin('intruder'), false);
    h.join('u1'); h.join('u2');
    const fulls = h.of(OP.STATE_SYNC).filter(s => s.data.full);
    assert.strictEqual(fulls.length, 2);
    assert(fulls[0].data.walls.length === 6 && fulls[0].data.barrels.length === 4 && fulls[0].data.props.length === 8);
    same(fulls[0].data.props[0], { propId: 'p0_0', kind: 'sandbags', side: 0, x: 2.3, z: -13.2, yaw: 0, hp: 3, maxHp: 3, broken: false });
    assert(h.of(OP.STATE_SYNC).filter(s => !s.data.full).every(s => s.data.props === undefined), 'props only in the full sync');
    assert(h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE'), 'reaches aiming');
    const shooter = h.state.shooterId, defender = h.state.players[h.state.defenderId];
    // Blind hiding: the shooter got exactly one reveal at the start of aiming.
    assert(h.of(OP.PLAYER_MOVE).some(m => m.to[0] === shooter));
    let guard = 0;
    while (h.state.phase !== 'MATCH_END' && guard++ < 50) {
        if (h.state.phase === 'AIMING_SHOOTING_PHASE' && h.state.shooterId === shooter)
            h.send(shooter, OP.SHOT_FIRED, hitOn(defender, 'HEAD'));
        h.step(10);
    }
    const over = h.last(OP.MATCH_OVER);
    assert(over, 'match over sent');
    assert.strictEqual(over.data.winnerId, shooter);
    // One hit ends a turn, so it took two turns. Two headshots (60 each) win the match: 100 base + 2 * 5.
    same(over.data.rewards[shooter], { coins: 110, gems: 0, trophies: 30, streak: 1, firstWin: 100, xp: 120, level: 2, levelsUp: 1, levelCoins: 80, levelGems: 0, stars: 2, stats: { shots: 2, hits: 2, headshots: 2, damage: 100, coverBroken: 0 } });
    same(over.data.rewards[defender.userId].stats, NO_STATS);
    assert.strictEqual(h.nk.wallets[shooter].coins, 290, 'duel 110, first win 100, level two 80');
    assert.strictEqual(h.nk.leaderboard['trophies/' + shooter], 30);
});

test('Rejects wrong sender, wrong phase and implausible hits', () => {
    const h = new Harness(mod, {});
    h.join('u1'); h.join('u2');
    h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE');
    const defenderId = h.state.defenderId;
    h.send(defenderId, OP.SHOT_FIRED, { hitType: 'MISS' });
    h.step();
    assert.strictEqual(h.last(OP.SHOT_RESULT).data.reason, 'not_shooter');
    h.send(h.state.shooterId, OP.SHOT_FIRED, { hitType: 'BODY', targetId: defenderId, worldHit: [9, 1, 0] });
    h.step();
    const r = h.last(OP.SHOT_RESULT).data;
    assert.strictEqual(r.hitType, 'MISS');
    assert.strictEqual(h.state.players[defenderId].hp, 100);
});

test('Wall impacts use server radius; barrels explode once and carve walls', () => {
    const h = new Harness(mod, {});
    h.join('u1'); h.join('u2');
    h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE');
    const s = h.state.shooterId;
    h.send(s, OP.SHOT_FIRED, wallShot('w0_tall_l', [1.2, 1.0]));
    h.step();
    const impact = h.last(OP.WALL_IMPACT).data;
    assert.strictEqual(impact.radius, 0.25);
    assert.strictEqual(impact.impactIndex, 0);
    h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE');
    h.send(s, OP.SHOT_FIRED, { hitType: 'BARREL', barrelId: 'b0_0' });
    h.step();
    const blast = h.last(OP.BARREL_EXPLODE).data;
    assert(blast.affectedWalls.length > 0);
    assert.strictEqual(h.state.impactHistory.length, 1 + blast.affectedWalls.length);
    assert(h.state.barrels.find(b => b.barrelId === 'b0_0').exploded);
});

test('Resolve waits for chunk settle, then force-locks at last pose', () => {
    const h = new Harness(mod, {});
    h.join('u1'); h.join('u2');
    h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE');
    const s = h.state.shooterId;
    h.send(s, OP.SHOT_FIRED, { hitType: 'MISS' });
    h.send(s, OP.CHUNK_TRANSFORM, { chunkId: 'w0_tall_l_0_0', wallId: 'w0_tall_l', pos: [-2.8, 0.9, -13], rot: [0, 0, 0, 1] });
    h.step(12);
    assert.strictEqual(h.state.phase, 'RESOLVE_SHOT');
    h.step(25);
    assert.strictEqual(h.state.phase, 'AIMING_SHOOTING_PHASE');
    const settled = h.last(OP.CHUNK_SETTLED);
    assert(settled && settled.data.chunkId === 'w0_tall_l_0_0');
});

test('Reconnect within grace gets a full sync; timeout forfeits', () => {
    const h = new Harness(mod, {});
    h.join('u1'); h.join('u2');
    h.until(() => h.state.phase === 'HIDING_PHASE');
    h.leave('u2');
    h.step(50);
    assert(h.tryJoin('u2'));
    h.join('u2');
    const full = h.sent.filter(s => s.op === OP.STATE_SYNC && s.data.full && s.to[0] === 'u2');
    assert.strictEqual(full.length, 2, 'initial + rejoin full sync');
    h.leave('u2');
    h.step(160);
    const over = h.last(OP.MATCH_OVER);
    assert(over && over.data.reason === 'FORFEIT' && over.data.winnerId === 'u1');
});

test('Bot match: bot hides, aims, fires via BOT_SHOT and accepts the report', () => {
    const h = new Harness(mod, { bot: true, humanId: 'u1', trophies: 0 });
    assert.strictEqual(h.tryJoin('u2'), false, 'bot match is reserved');
    h.join('u1');
    const botId = h.state.botId;
    h.state.players[botId].frags = 0;    // two hits and a frag would end the match before the swap; frags have their own test
    let botShotResolved = false;
    let sawBotShot = false, sawHumanTurn = false, guard = 0;
    while (h.alive && h.state.phase !== 'MATCH_END' && guard++ < 3000 && !(botShotResolved && sawHumanTurn)) {
        h.step();
        botShotResolved = h.of(OP.SHOT_RESULT).some(r => r.data.shooterId === botId && r.data.valid);
        const shot = h.sent.find(s => s.op === OP.BOT_SHOT && !s.handled);
        if (shot) {
            shot.handled = true;
            sawBotShot = true;
            assert(shot.to.length === 1 && shot.to[0] === 'u1', 'BOT_SHOT goes only to the human');
            const me = h.state.players.u1;
            h.send('u1', OP.BOT_SHOT_REPORT, Object.assign(hitOn(me, 'BODY'), { origin: shot.data.origin, dir: shot.data.dir }));
        }
        if (h.state.shooterId === 'u1' && h.state.phase === 'AIMING_SHOOTING_PHASE') sawHumanTurn = true;
    }
    assert(sawBotShot, 'bot fired');
    const botResults = h.of(OP.SHOT_RESULT).filter(r => r.data.shooterId === botId && r.data.valid);
    assert(botResults.length > 0, 'bot shot resolved');
    assert(botResults.some(r => r.data.damageDealt > 0), 'reported hit dealt damage');
    assert(sawHumanTurn, 'roles swapped to the human');
    assert(h.of(OP.AIM_UPDATE).some(a => a.data.userId === botId), 'bot streamed its laser');
});

test('Meta RPCs: starter grant, buy, upgrade, equip', () => {
    const nk = mockNk();
    const ctx = { userId: 'p1' };
    mod.afterAuthenticateDevice(ctx, logger, nk, { created: true }, {});
    let prof = JSON.parse(mod.rpcGetProfile(ctx, logger, nk, ''));
    assert.strictEqual(prof.coins, 500);
    assert.deepStrictEqual(prof.unlockedWeapons, ['rifle_scout']);
    assert.throws(() => mod.rpcEquipLoadout(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_hawk' })));
    assert.throws(() => mod.rpcBuyWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })), e => e.message === 'level too low');
    seed(nk, 'player_stats', { xp: 1000 }); // level 6
    assert.throws(() => mod.rpcBuyWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })), e => e.message === 'not enough coins');
    prof = JSON.parse(mod.rpcUpgradeWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_scout' })));
    assert.strictEqual(prof.weaponLevels.rifle_scout, 1);
    assert.strictEqual(prof.coins, 350);
    nk.walletUpdate('p1', { coins: 2000 });
    prof = JSON.parse(mod.rpcBuyWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })));
    prof = JSON.parse(mod.rpcEquipLoadout(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })));
    assert.strictEqual(prof.weaponId, 'rifle_breaker');
});

test('Arenas: every layout is mirrored and random creation uses all of them', () => {
    const seen = {};
    for (let i = 0; i < 600; i++) seen[new Harness(mod, { arenaId: undefined, trophies: 650 }).state.arenaId] = true;
    same(Object.keys(seen).sort(), Object.keys(mod.ARENAS).sort());
    assert.strictEqual(Object.keys(seen).length, 12);
    const expected = {
        rooftop: { walls: ['tall_l', 'mid_c', 'low_r'], props: ['sandbags', 'crate', 'plate', 'airunit'] },
        harbor: { walls: ['tall_r', 'low_l', 'mid_b'], props: ['crate', 'crate', 'bunker', 'barrier'] },
        neon: { walls: ['mid_l', 'mid_r', 'tall_b'], props: ['airunit', 'barrier', 'plate', 'tires'] },
    };
    for (const id in expected) {
        const s = new Harness(mod, { arenaId: id }).state;
        same(s.walls.filter(w => w.side === 0).map(w => w.wallId), expected[id].walls.map(n => 'w0_' + n));
        same(s.props.filter(p => p.side === 0).map(p => p.kind), expected[id].props);
        for (const [list, key] of [[s.walls, 'wallId'], [s.props, 'propId'], [s.barrels, 'barrelId']]) {
            for (const a of list.filter(o => o[key][1] === '0')) {
                const b = list.find(o => o[key] === a[key][0] + '1' + a[key].slice(2));
                assert(b && b.x === 0 - a.x && b.z === 0 - a.z, id + ' ' + a[key] + ' mirrored');
            }
        }
    }
});

test('Frag: announced at once, damages by distance, is dodged by moving away', () => {
    let h = duel();
    h.move(1);
    const used = h.gadget(h.shooter, 'FRAG', 2);
    same(used.data, { userId: h.shooter.userId, gadget: 'FRAG', stage: 'USED', x: 2, z: h.defender.z, seconds: 1.4, playerDamages: [], hp: 100 });
    assert.strictEqual(used.to.length, 2, 'both players see the landing point');
    assert.strictEqual(h.shooter.frags, 0);
    assert.strictEqual(h.state.shotsLeft, 3, 'costs no shot');
    h.step(12);
    assert.strictEqual(h.defender.hp, 100, 'still on the fuse');
    h.step(3);
    const boom = h.last(OP.GADGET_EVENT).data;
    assert.strictEqual(boom.stage, 'DETONATED');
    same(boom.playerDamages, [{ userId: h.defender.userId, damage: Math.round(45 * (1 - 1 / 2.6)), remainingHp: 72 }]);
    assert.strictEqual(h.sent[h.sent.indexOf(h.last(OP.GADGET_EVENT)) + 1].op, OP.STATE_SYNC, 'sync follows');

    h = duel();
    h.move(-3);
    h.gadget(h.shooter, 'FRAG', -3);
    h.move(1);
    h.step(15);
    assert.strictEqual(h.last(OP.GADGET_EVENT).data.stage, 'DETONATED');
    same(h.last(OP.GADGET_EVENT).data.playerDamages, []);
    assert.strictEqual(h.defender.hp, 100);

    h = duel();
    h.move(5);
    assert.strictEqual(h.gadget(h.shooter, 'FRAG', 99).data.x, 5, 'clamped to the lane');
    h.move(2.45);
    h.step(14);
    assert.strictEqual(h.defender.hp, 95, 'at least 5 damage at the edge');
});

test('Frag: the turn does not swap while it is in the air', () => {
    let h = duel();
    h.until(() => h.state.aimTimeRemaining < 0.35);
    const shooter = h.state.shooterId;
    h.move(-4);
    h.gadget(h.shooter, 'FRAG', 4);
    h.step(8);
    assert.strictEqual(h.state.phase, AIMING);
    assert.strictEqual(h.state.aimTimeRemaining, 0, 'timer clamps at 0');
    assert.strictEqual(h.state.shooterId, shooter);
    h.step(8);
    assert.strictEqual(h.last(OP.GADGET_EVENT).data.stage, 'DETONATED');
    assert.strictEqual(h.state.phase, HIDING);
    assert.notStrictEqual(h.state.shooterId, shooter);

    h = duel();
    h.state.shotsLeft = 1;
    h.gadget(h.shooter, 'FRAG', 4);
    h.shoot({ hitType: 'MISS' });
    h.step(9);
    assert.strictEqual(h.state.phase, RESOLVE, 'resolve waits past its minimum');
    h.step(8);
    assert.strictEqual(h.state.phase, HIDING);
});

test('Frag can knock out', () => {
    const h = duel();
    h.move(0);
    h.defender.hp = 20;
    h.gadget(h.shooter, 'FRAG', 0);
    h.step(15);
    assert.strictEqual(h.last(OP.MATCH_OVER).data.winnerId, h.state.shooterId);
    assert.strictEqual(h.last(OP.MATCH_OVER).data.rewards[h.state.shooterId].stats.damage, 20, 'overkill does not count');
});

test('Smoke hides moves and syncs from the shooter, expires with one update, clears on swap', () => {
    const h = duel();
    h.move(1);
    const shooterId = h.state.shooterId, defenderId = h.state.defenderId;
    const moves = () => h.of(OP.PLAYER_MOVE).filter(m => m.to.includes(shooterId)).length;
    const used = h.gadget(h.defender, 'SMOKE').data;
    assert.strictEqual(used.stage, 'USED');
    assert.strictEqual(used.seconds, 6);
    assert.strictEqual(used.x, 0, 'does not give the position away');
    const before = moves();
    h.move(3); h.move(4);
    h.defender.hp = 50;
    h.gadget(h.defender, 'MEDKIT');   // forces a sync during smoke
    assert.strictEqual(moves(), before, 'no moves relayed');
    const xIn = (viewer) => h.lastTo(OP.STATE_SYNC, viewer).data.players.find(p => p.userId === defenderId).x;
    assert.strictEqual(xIn(shooterId), 1, 'shooter sync keeps the last seen position');
    assert.strictEqual(xIn(defenderId), 4);
    assert(h.lastTo(OP.STATE_SYNC, shooterId).data.smokeLeft > 0);
    h.step(52);
    assert(h.state.smokeLeft > 0 && moves() === before, 'still hidden just before the end');
    h.step(6);
    assert.strictEqual(h.state.smokeLeft, 0);
    assert.strictEqual(moves(), before + 1, 'exactly one update');
    assert.strictEqual(h.lastTo(OP.PLAYER_MOVE, shooterId).data.x, 4);
    h.move(2);
    assert.strictEqual(moves(), before + 2, 'moves flow again');

    const g = duel({}, HIDING);
    g.gadget(g.defender, 'SMOKE');
    g.step(20);
    assert.strictEqual(g.state.smokeLeft, 6, 'does not burn while hiding');
    g.until(() => g.state.phase === AIMING);
    g.step(3);
    assert.strictEqual(g.of(OP.PLAYER_MOVE).length, 0, 'no reveal when aiming starts in smoke');
    g.state.shotsLeft = 1;
    g.shoot({ hitType: 'MISS' });
    g.until(() => g.state.phase === HIDING);
    assert.strictEqual(g.state.smokeLeft, 0, 'cleared on swap');
});

test('Medkit heals up to the cap and is denied at full health', () => {
    const h = duel();
    const denied = h.gadget(h.defender, 'MEDKIT');
    assert.strictEqual(denied.data.stage, 'DENIED');
    assert.strictEqual(denied.data.reason, 'full_health');
    same(denied.to, [h.state.defenderId], 'only the sender is told');
    assert.strictEqual(h.defender.medkits, 1, 'costs nothing');
    h.defender.hp = 85;
    assert.strictEqual(h.gadget(h.defender, 'MEDKIT').data.hp, 100);
    assert.strictEqual(h.lastTo(OP.STATE_SYNC, h.state.shooterId).data.players.find(p => p.userId === h.state.defenderId).medkits, 0);

    const g = duel();
    g.defender.hp = 40;
    assert.strictEqual(g.gadget(g.defender, 'MEDKIT').data.hp, 70);
});

test('Gadgets: wrong role, wrong phase, no charge and unknown ids are denied for free', () => {
    const h = duel({}, HIDING);
    const reason = (user, gadget, x) => { const e = h.gadget(user, gadget, x).data; assert.strictEqual(e.stage, 'DENIED'); return e.reason; };
    assert.strictEqual(reason(h.shooter, 'FRAG', 0), 'wrong_phase');
    assert.strictEqual(reason(h.shooter, 'SMOKE'), 'wrong_role');
    assert.strictEqual(reason(h.shooter, 'NUKE'), 'unknown_gadget');
    h.until(() => h.state.phase === AIMING);
    assert.strictEqual(reason(h.defender, 'FRAG', 0), 'wrong_role');
    h.shooter.hp = 50;
    assert.strictEqual(reason(h.shooter, 'MEDKIT'), 'wrong_role');
    for (const p of [h.shooter, h.defender]) same([p.frags, p.smokes, p.medkits], [1, 1, 1]);
    h.gadget(h.shooter, 'FRAG', 4);
    assert.strictEqual(reason(h.shooter, 'FRAG', 4), 'no_charge');
    h.gadget(h.defender, 'SMOKE');
    assert.strictEqual(reason(h.defender, 'SMOKE'), 'no_charge');

    const early = duel({}, 'ROUND_PREP');
    assert.strictEqual(early.gadget(early.state.players.u1, 'SMOKE').data.reason, 'wrong_role', 'no roles before the first turn');
    const g = duel();
    g.shoot({ hitType: 'MISS' });
    assert.strictEqual(g.gadget(g.shooter, 'FRAG', 0).data.reason, 'wrong_phase', 'not while resolving');
});

test('Props count bullets, break once, and invalid or broken props are a miss', () => {
    const h = duel();
    h.state.shotsLeft = 9;
    const shootProp = (propId) => { h.until(() => h.state.phase === AIMING); return h.shoot(propShot(propId)); };
    let r = shootProp('p0_1');
    assert.strictEqual(r.hitType, 'MISS', 'it went through and hit nobody');
    assert.strictEqual(r.pierced[0].id, 'p0_1');
    same(h.last(OP.PROP_STATE).data, { propId: 'p0_1', hp: 1, broken: false });
    shootProp('p0_1');
    same(h.last(OP.PROP_STATE).data, { propId: 'p0_1', hp: 0, broken: true });
    assert.strictEqual(h.shooter.stats.coverBroken, 1);
    assert.strictEqual(shootProp('p0_1').pierced.length, 0, 'already broken');
    assert.strictEqual(shootProp('p0_9').pierced.length, 0, 'unknown');
    assert.strictEqual(shootProp(undefined).pierced.length, 0, 'missing id');
    assert.strictEqual(h.of(OP.PROP_STATE).length, 2);
    assert.strictEqual(h.shooter.stats.damage, 0, 'props are not player damage');
    assert.strictEqual(h.shooter.stats.hits, 0);
    // A late joiner sees the broken prop.
    h.leave('u2'); h.join('u2');
    assert(h.of(OP.STATE_SYNC).filter(s => s.data.full).pop().data.props.find(p => p.propId === 'p0_1').broken);
});

test('Barrels damage props by horizontal distance and count as broken cover', () => {
    const h = duel();
    h.move(h.defender.side === 0 ? -5 : 5, 'STAND', 17.5);   // clear of both blasts, or a hit would end the turn
    h.shoot({ hitType: 'BARREL', barrelId: 'b0_0' });   // 1.1,-12.4 vs sandbags 2.3,-13.2
    same(h.of(OP.PROP_STATE).map(s => s.data).filter(p => p.propId === 'p0_0'), [{ propId: 'p0_0', hp: 2, broken: false }]);
    assert.strictEqual(h.shooter.stats.coverBroken, 1, 'the barrel');
    h.until(() => h.state.phase === AIMING);
    h.state.props.find(p => p.propId === 'p1_0').hp = 1;
    h.shoot({ hitType: 'BARREL', barrelId: 'b1_0' });
    assert(h.state.props.find(p => p.propId === 'p1_0').broken);
    assert.strictEqual(h.shooter.stats.coverBroken, 3, 'second barrel and the prop it broke');
});

test('Sudden death multiplies shots and frags from round 9, not what cover takes', () => {
    const at = (round) => { const h = duel(); h.state.round = round; return h; };
    assert.strictEqual(at(8).shootDefender('BODY').damageDealt, 40);
    const h = at(9);
    assert.strictEqual(h.shootDefender('BODY').damageDealt, 60);
    assert.strictEqual(h.last(OP.STATE_SYNC).data.suddenDeath, true);
    assert.strictEqual(at(9).shootDefender('HEAD').damageDealt, 120);
    assert.strictEqual(duel().last(OP.STATE_SYNC).data.suddenDeath, false);

    const p = at(9);
    p.shoot(propShot('p0_0'));
    assert.strictEqual(p.last(OP.PROP_STATE).data.hp, 2);
    const f = at(9);
    f.move(0);
    f.gadget(f.shooter, 'FRAG', 0);
    f.step(15);
    assert.strictEqual(f.defender.hp, 100 - Math.round(45 * 1.5));
});

test('Bot: props are cover until broken, low ones need a crouch', () => {
    const h = new Harness(mod, { bot: true, humanId: 'u1' });
    const near = (x) => mod.botCoverSpots(h.state, 0).filter(s => Math.abs(s.x - x) < 0.5 && s.z > -14.8);
    assert(near(4.3).length >= 3 && near(4.3).every(s => s.crouch), 'crouch behind the crate');
    assert(near(-2.8).length >= 1 && near(-2.8).every(s => !s.crouch), 'stand behind the tall wall');
    h.state.props.find(p => p.propId === 'p0_1').broken = true;
    assert.strictEqual(near(4.3).length, 0);
});

test('Bot: uses medkit, smoke and frag through the normal rules', () => {
    const start = (botShoots) => {
        const h = new Harness(mod, { bot: true, humanId: 'u1' });
        h.join('u1');
        assert(h.until(() => h.state.phase === HIDING && (h.state.shooterId === h.state.botId) === botShoots, 2000));
        return h;
    };
    const used = (h, gadget) => h.of(OP.GADGET_EVENT).filter(e => e.data.gadget === gadget && e.data.stage === 'USED' && e.data.userId === h.state.botId);
    let h = start(false);
    const bot = h.state.players[h.state.botId];
    bot.hp = 40;
    h.state.bot.wantsSmoke = true;
    h.until(() => h.state.phase === AIMING);
    assert.strictEqual(used(h, 'MEDKIT').length, 1);
    assert.strictEqual(bot.hp, 70);
    h.step(2);
    assert.strictEqual(used(h, 'SMOKE').length, 1);
    bot.hp = 40;
    h.step(30);
    assert.strictEqual(used(h, 'MEDKIT').length, 1, 'only one charge');

    h = start(true);
    h.state.bot.wantsFrag = true;
    h.move(3);
    h.until(() => used(h, 'FRAG').length > 0 || h.state.phase === RESOLVE, 200);
    assert.strictEqual(used(h, 'FRAG').length, 1);
    assert(Math.abs(used(h, 'FRAG')[0].data.x - 3) <= 0.8, 'near the last known position');
    assert.strictEqual(h.state.players[h.state.botId].frags, 0);
});

test('Bot: smoke hides the target from it and widens its spread', () => {
    const offset = (smoke) => {
        const h = new Harness(mod, { bot: true, humanId: 'u1' });
        h.join('u1');
        h.until(() => h.state.phase === AIMING && h.state.shooterId === h.state.botId, 2000);
        h.state.bot.wantsFrag = false;
        h.move(0);
        if (smoke) { h.gadget(h.defender, 'SMOKE'); h.move(4); }
        h.state.bot.aimTarget = null;
        const shots = h.of(OP.BOT_SHOT).length;
        sandboxMath.random = () => 0.999;    // widest spread, body shot, no barrel
        try { h.until(() => h.of(OP.BOT_SHOT).length > shots, 100); } finally { sandboxMath.random = realRandom; }
        const s = h.last(OP.BOT_SHOT).data;
        const reach = (h.state.shownZ - s.origin[2]) / s.dir[2];
        return s.origin[0] + s.dir[0] * reach;    // where it crosses the defender's line; the last seen x is 0
    };
    const clear = Math.abs(offset(false)), smoked = Math.abs(offset(true));
    assert(clear > 0.3 && clear < 1.2, 'clear ' + clear);
    assert(smoked > clear * 2.5 && smoked < clear * 3.5, 'smoked ' + smoked);
});

test('Old stored profiles are migrated and unknown heroes read as rook', () => {
    const nk = mockNk();
    setDay(20000);
    seed(nk, 'player_loadout', { weaponId: 'rifle_hawk', characterId: 'operator', skinId: 'gold_camo' });
    seed(nk, 'player_inventory', { unlockedWeapons: ['rifle_scout', 'rifle_hawk'], weaponLevels: { rifle_hawk: 2 }, unlockedSkins: ['default'] });
    seed(nk, 'player_stats', { trophies: 340, wins: 12, matches: 20 });
    const p = rpc(nk, 'rpcGetProfile');
    assert.strictEqual(p.characterId, 'rook');
    assert.strictEqual(p.skinId, 'default');
    assert.strictEqual(p.weaponId, 'rifle_hawk');
    assert.strictEqual(p.weaponLevels.rifle_hawk, 2);
    same(p.unlockedHeroes, ['rook', 'reef']);
    same([p.trophies, p.bestTrophies, p.wins, p.matches, p.winStreak, p.dailyDay, p.dailyStreak, p.day], [340, 340, 12, 20, 0, 0, 0, 20000]);
    same(p.missions.map(m => m.progress), [0, 0, 0]);
    assert.strictEqual(reward(nk, true).trophies, 30);
    assert.strictEqual(rpc(nk, 'rpcGetProfile').trophies, 370);
    same(rpc(mockNk(), 'rpcGetProfile').unlockedWeapons, ['rifle_scout'], 'nothing stored at all');
});

test('Heroes: prices, ownership, equip rules', () => {
    const nk = mockNk();
    newPlayer(nk, { coins: 799, gems: 60 });
    assert.throws(() => rpc(nk, 'rpcEquipLoadout', { characterId: 'ace' }), fails('character not unlocked'));
    assert.throws(() => rpc(nk, 'rpcEquipLoadout', { characterId: 'operator' }), fails('unknown character'));
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'constructor' }), fails('unknown character'));
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'reef' }), fails('already owned'));
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'ace' }), fails('not enough coins'));
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'bishop' }), fails('not enough gems'));
    nk.wallets.p1.coins = 800;
    let p = rpc(nk, 'rpcBuyHero', { characterId: 'ace' });
    assert.strictEqual(p.coins, 0);
    assert(p.unlockedHeroes.includes('ace') && p.unlockedSkins.includes('ace'), 'the hero brings its skin');
    p = rpc(nk, 'rpcBuyHero', { characterId: 'frost' });
    assert.strictEqual(p.gems, 0);
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'frost' }), fails('already owned'));
    p = rpc(nk, 'rpcEquipLoadout', { characterId: 'frost', skinId: 'ace' });
    same([p.characterId, p.skinId], ['frost', 'ace']);
});

test('Skins: bought alone per tier, equip needs ownership, default always works', () => {
    const nk = mockNk();
    newPlayer(nk, { coins: 900, gems: 75 });
    assert.throws(() => rpc(nk, 'rpcEquipLoadout', { skinId: 'nova' }), fails('skin not unlocked'));
    assert.throws(() => rpc(nk, 'rpcBuySkin', { skinId: 'nope' }), fails('unknown skin'));
    assert.strictEqual(rpc(nk, 'rpcBuySkin', { skinId: 'nova' }).coins, 600);
    assert.strictEqual(rpc(nk, 'rpcBuySkin', { skinId: 'volt' }).coins, 0);
    assert.strictEqual(rpc(nk, 'rpcBuySkin', { skinId: 'echo' }).gems, 50);
    assert.strictEqual(rpc(nk, 'rpcBuySkin', { skinId: 'marshal' }).gems, 0);
    assert.throws(() => rpc(nk, 'rpcBuySkin', { skinId: 'nova' }), fails('already owned'));
    assert.throws(() => rpc(nk, 'rpcEquipLoadout', { characterId: 'nova' }), fails('character not unlocked'), 'a skin is not the hero');
    assert.strictEqual(rpc(nk, 'rpcEquipLoadout', { skinId: 'nova' }).skinId, 'nova');
    assert.strictEqual(rpc(nk, 'rpcEquipLoadout', { skinId: 'default' }).skinId, 'default');
});

test('Racing purchases charge once', () => {
    const nk = mockNk();
    newPlayer(nk, { coins: 5000 });
    nk.beforeCommit = () => rpc(nk, 'rpcBuyHero', { characterId: 'ace' });
    assert.throws(() => rpc(nk, 'rpcBuyHero', { characterId: 'ace' }), fails('already owned'));
    assert.strictEqual(nk.wallets.p1.coins, 4200);
    nk.beforeCommit = () => rpc(nk, 'rpcBuyHero', { characterId: 'nova' });
    const p = rpc(nk, 'rpcBuyHero', { characterId: 'fern' });
    assert(p.unlockedHeroes.includes('nova') && p.unlockedHeroes.includes('fern'), 'neither purchase is lost');
    assert.strictEqual(p.coins, 2600);
});

test('Daily reward: 7-day cycle, continues next day, resets after a gap', () => {
    const nk = mockNk();
    newPlayer(nk);
    const expected = [[100, 0], [150, 0], [0, 10], [250, 0], [300, 0], [0, 15], [500, 25], [100, 0]];
    let coins = 0, gems = 0;
    expected.forEach(([c, g], i) => {
        setDay(20000 + i);
        const p = rpc(nk, 'rpcClaimDaily');
        coins += c; gems += g;
        same([p.coins, p.gems, p.dailyStreak, p.dailyDay], [coins, gems, i % 7 + 1, 20000 + i]);
        assert.throws(() => rpc(nk, 'rpcClaimDaily'), fails('already claimed'));
    });
    setDay(20008);
    assert.strictEqual(rpc(nk, 'rpcClaimDaily').dailyStreak, 2);
    setDay(20010);
    assert.strictEqual(rpc(nk, 'rpcClaimDaily').dailyStreak, 1, 'missed a day');
});

test('Racing daily claims pay once', () => {
    const nk = mockNk();
    newPlayer(nk);
    setDay(20000);
    let inner = null;
    nk.beforeCommit = () => { inner = rpc(nk, 'rpcClaimDaily'); };
    assert.throws(() => rpc(nk, 'rpcClaimDaily'), fails('already claimed'));
    assert.strictEqual(inner.coins, 100);
    assert.strictEqual(nk.wallets.p1.coins, 100);
});

test('Missions: daily pick, progress, claim once, reset on the next day', () => {
    const nk = mockNk();
    newPlayer(nk);
    setDay(19998);    // 19998 % 6 = 0 -> pool entries 0, 2, 4
    same(rpc(nk, 'rpcGetProfile').missions[0], { id: 'play_3', metric: 'matches', target: 3, progress: 0, claimed: false, coins: 120, gems: 0 });
    same(rpc(nk, 'rpcGetProfile').missions.map(m => m.id), ['play_3', 'headshots_3', 'damage_300']);
    assert.throws(() => rpc(nk, 'rpcClaimMission', { missionId: 'play_3' }), fails('mission not complete'));
    assert.throws(() => rpc(nk, 'rpcClaimMission', { missionId: 'win_2' }), fails("not one of today's missions"));
    reward(nk, false, { headshots: 2, damage: 90 }, true);
    same(rpc(nk, 'rpcGetProfile').missions.map(m => m.progress), [1, 2, 90]);
    reward(nk, false, { headshots: 2, damage: 90 }, true);
    same(rpc(nk, 'rpcGetProfile').missions.map(m => m.progress), [2, 3, 180], 'capped at the target');
    let p = rpc(nk, 'rpcClaimMission', { missionId: 'headshots_3' });
    assert.strictEqual(p.gems, 5);
    assert(p.missions[1].claimed);
    assert.throws(() => rpc(nk, 'rpcClaimMission', { missionId: 'headshots_3' }), fails('already claimed'));

    reward(nk, false, {}, true);
    const coins = nk.wallets.p1.coins;
    nk.beforeCommit = () => rpc(nk, 'rpcClaimMission', { missionId: 'play_3' });
    assert.throws(() => rpc(nk, 'rpcClaimMission', { missionId: 'play_3' }), fails('already claimed'), 'race');
    assert.strictEqual(nk.wallets.p1.coins, coins + 120);

    setDay(19999);    // entries 1, 3, 5
    p = rpc(nk, 'rpcGetProfile');
    same(p.missions.map(m => [m.id, m.progress, m.claimed]), [['win_2', 0, false], ['break_5', 0, false], ['hits_6', 0, false]]);
    reward(nk, true, { hits: 4, coverBroken: 3 });
    same(rpc(nk, 'rpcGetProfile').missions.map(m => m.progress), [1, 3, 4]);
    setDay(20004);    // the same pick as day 19998
    same(rpc(nk, 'rpcGetProfile').missions.map(m => [m.id, m.progress, m.claimed]), [['play_3', 0, false], ['headshots_3', 0, false], ['damage_300', 0, false]]);
});

test('A match reward racing a claim loses neither', () => {
    const nk = mockNk();
    newPlayer(nk);
    setDay(20000);
    nk.beforeCommit = () => rpc(nk, 'rpcClaimDaily');
    reward(nk, true);
    const p = rpc(nk, 'rpcGetProfile');
    same([p.coins, p.dailyDay, p.wins, p.trophies], [380, 20000, 1, 30], 'daily 100, duel 100, first win 100, level two 80');
});

test('Leagues pay gems only the first time', () => {
    const nk = mockNk();
    newPlayer(nk);
    seed(nk, 'player_stats', { trophies: 180, bestTrophies: 180 });
    assert.strictEqual(reward(nk, true).gems, 10, 'Silver');
    assert.strictEqual(reward(nk, false).gems, 0);
    const back = reward(nk, true);     // 210 -> 190 -> 220
    assert.strictEqual(back.gems, 0, 'not again');
    same([rpc(nk, 'rpcGetProfile').trophies, rpc(nk, 'rpcGetProfile').bestTrophies, nk.wallets.p1.gems], [220, 220, 10]);
    for (const [from, gems] of [[490, 15], [890, 20], [1390, 30], [1990, 50]]) {
        seed(nk, 'player_stats', { trophies: from, bestTrophies: from });
        assert.strictEqual(reward(nk, true).gems, gems);
    }
});

test('Win streak bonus grows by 10% to 50%, headshots add coins, a loss resets', () => {
    const nk = mockNk();
    newPlayer(nk);
    same([1, 2, 3, 4, 5, 6, 7].map(() => reward(nk, true).coins), [100, 110, 120, 130, 140, 150, 150]);
    const loss = reward(nk, false, { headshots: 2 });
    same([loss.coins, loss.streak], [30, 0]);
    same([reward(nk, true, {}, true).coins, reward(nk, true, { headshots: 1 }, true).coins], [60, 71]);
    assert.strictEqual(rpc(nk, 'rpcGetProfile').winStreak, 2);
});

test('Levels: XP for wins and losses, paid once, open rifles, old players start where they belong', () => {
    const nk = mockNk();
    newPlayer(nk);
    let r = reward(nk, false, { headshots: 1 });
    same([r.xp, r.level, r.levelsUp], [60, 1, 0]);
    r = reward(nk, false);                       // 110 XP
    same([r.level, r.levelsUp, r.levelCoins, r.levelGems], [2, 1, 80, 0]);
    let p = rpc(nk, 'rpcGetProfile');
    same([p.xp, p.unlockedWeapons], [110, ['rifle_scout', 'rifle_ranger']], 'the second rifle is a present');
    seed(nk, 'player_stats', { xp: 699 });
    r = reward(nk, true);
    same([r.level, r.levelCoins, r.levelGems], [5, 140, 10], 'gems on every fifth level');
    nk.wallets.p1.coins = 9000;
    assert.throws(() => rpc(nk, 'rpcBuyWeapon', { weaponId: 'rifle_breaker' }), fails('level too low'));
    assert(rpc(nk, 'rpcBuyWeapon', { weaponId: 'rifle_viper' }).unlockedWeapons.includes('rifle_viper'));
    seed(nk, 'player_stats', { wins: 6, matches: 10 });
    assert.strictEqual(rpc(nk, 'rpcGetProfile').xp, 800);
});

test('First win of the day pays extra once; early losses cost no trophies', () => {
    const nk = mockNk();
    setDay(20000);
    newPlayer(nk);
    same([reward(nk, false).firstWin, reward(nk, true).firstWin, reward(nk, true).firstWin], [0, 100, 0]);
    setDay(20001);
    assert.strictEqual(reward(nk, true).firstWin, 100);
    for (const [from, pvp, bot] of [[99, 0, 0], [100, -10, -5], [200, -20, -10]]) {
        seed(nk, 'player_stats', { trophies: from });
        assert.strictEqual(reward(nk, false).trophies, pvp);
        seed(nk, 'player_stats', { trophies: from });
        assert.strictEqual(reward(nk, false, {}, true).trophies, bot);
    }
});

test('Supply crate: five stars, races open it once, gear is certain in the fifth, never something owned', () => {
    const nk = mockNk();
    newPlayer(nk);
    same([reward(nk, true).stars, reward(nk, false).stars], [2, 1]);
    assert.throws(() => rpc(nk, 'rpcOpenCrate'), fails('crate not full'));
    reward(nk, true);
    nk.wallets.p1 = { coins: 0, gems: 0 };
    nk.beforeCommit = () => rpc(nk, 'rpcOpenCrate');
    assert.throws(() => rpc(nk, 'rpcOpenCrate'), fails('crate not full'));
    const p = rpc(nk, 'rpcGetProfile');
    assert(p.crateStars === 0 && p.coins >= 80 && p.coins <= 160, 'paid once');

    try {
        sandboxMath.random = () => 0.99;           // no luck at all
        seed(nk, 'player_stats', { crateStars: 15 });
        for (let i = 0; i < 2; i++) same(rpc(nk, 'rpcOpenCrate').crate, { coins: 160, gems: 0, gear: '' });
        seed(nk, 'player_stats', { crateStars: 15, crateMisses: 4 });
        const lucky = rpc(nk, 'rpcOpenCrate');
        assert(lucky.crate.gear && lucky.unlockedGear.includes(lucky.crate.gear) && lucky.crateMisses === 0);
        const all = Object.keys(vm.runInContext('GEAR', mod));
        seed(nk, 'player_inventory', { unlockedGear: all });
        seed(nk, 'player_stats', { crateStars: 5, crateMisses: 4 });
        same(rpc(nk, 'rpcOpenCrate').crate, { coins: 360, gems: 0, gear: '' });
    } finally { sandboxMath.random = realRandom; }
    seed(nk, 'player_stats', { crateStars: 14 });
    assert.strictEqual(reward(nk, true).stars, 1, 'at most three full crates wait');
});

test('set_name validates and shows up in the profile and in matches', () => {
    const nk = mockNk();
    newPlayer(nk);
    for (const bad of ['ab', 'a'.repeat(17), 'bad!name', '   ', '']) assert.throws(() => rpc(nk, 'rpcSetName', { displayName: bad }), e => e.code === 3);
    assert.strictEqual(rpc(nk, 'rpcSetName', { displayName: 'Red_Fox-7 x' }).displayName, 'Red_Fox-7 x');
    const h = new Harness(mod, {});
    h.nk.names.u1 = 'Red Fox';
    h.join('u1'); h.join('u2');
    same(h.last(OP.STATE_SYNC).data.players.map(p => p.displayName), ['Red Fox', 'u2']);
});

test('get_leaderboard returns the top 50 and the own entry', () => {
    const nk = mockNk();
    same(rpc(nk, 'rpcGetLeaderboard', { board: 'trophies' }), { entries: [], own: null });
    for (let i = 0; i < 60; i++) nk.leaderboard['trophies/x' + i] = 1000 - i;
    nk.leaderboard['trophies/p1'] = 5;
    nk.names.x0 = 'Champion';
    const lb = rpc(nk, 'rpcGetLeaderboard', { board: 'trophies' });
    assert.strictEqual(lb.entries.length, 50);
    same(lb.entries[0], { rank: 1, userId: 'x0', displayName: 'Champion', score: 1000 });
    same(lb.own, { rank: 61, userId: 'p1', displayName: 'p1', score: 5 });
    reward(nk, true);
    same(rpc(nk, 'rpcGetLeaderboard', { board: 'weekly_wins' }).own, { rank: 1, userId: 'p1', displayName: 'p1', score: 1 });
    assert.throws(() => rpc(nk, 'rpcGetLeaderboard', { board: 'nope' }), fails('unknown board'));
});

test('A bullet goes through walls and props, breaks them, loses damage and still hits', () => {
    const h = duel();
    const side = h.defender.side;
    const r = h.shoot(hitOn(h.defender, 'BODY', [{ kind: 'WALL', id: 'w' + side + '_tall_l', localHit: [1, 1] }, { kind: 'PROP', id: 'p' + side + '_0' }]));
    assert.strictEqual(r.hitType, 'BODY');
    assert.strictEqual(r.damageDealt, Math.round(40 * 0.75 * 0.75));
    assert.strictEqual(r.pierced.length, 2);
    assert.strictEqual(h.of(OP.WALL_IMPACT).length, 1, 'the wall is carved');
    assert.strictEqual(h.last(OP.PROP_STATE).data.hp, 2, 'the sandbags are damaged');
    const g = duel();
    const many = g.shoot(hitOn(g.defender, 'BODY', Array(20).fill({ kind: 'COVER' })));
    assert.strictEqual(many.pierced.length, 8, 'capped');
    assert.strictEqual(many.damageDealt, 16, 'never below the floor');
});

test('No cover stops a bullet, and none survives the third one', () => {
    for (const kind of Object.keys(mod.PROP_KINDS)) assert(mod.PROP_KINDS[kind].hits <= 3, kind);
    const h = duel(), side = h.defender.side, plate = 'p' + side + '_2', wall = 'w' + side + '_tall_l';
    const r = h.shoot(hitOn(h.defender, 'HEAD', [{ kind: 'PROP', id: plate }]));
    same([r.hitType, r.damageDealt], ['HEAD', 60]);
    const g = duel(), at = 'w' + g.defender.side + '_tall_l';
    g.state.shotsLeft = 9;
    const radii = [];
    for (let i = 0; i < 3; i++) {
        g.until(() => g.state.phase === AIMING);
        g.shoot(wallShot(at, [1.2, 1]));
        const m = g.last(OP.WALL_IMPACT).data;
        radii.push(m.radius);
        assert.strictEqual(m.shatter, i === 2);
    }
    assert(radii[0] < radii[1] && radii[1] < radii[2], 'every hole is bigger');
    g.until(() => g.state.phase === AIMING);
    assert.strictEqual(g.shoot(wallShot(at, [1.2, 1])).pierced.length, 0, 'the wall is gone');
    const x = g.state.walls.find(w => w.wallId === at);
    same([mod.resolveMove(x.side, x.x, x.z, g.state.walls, [], [])], [{ x: x.x, z: x.z }]);
});

test('One hit ends the turn: roles swap and nothing else can hurt that player', () => {
    const h = duel();
    const shooter = h.state.shooterId, victim = h.defender;
    const z = victim.z;
    h.gadget(h.shooter, 'FRAG', victim.x, Math.abs(z));
    assert.strictEqual(h.shootDefender('BODY').turnOver, true);
    assert.strictEqual(victim.hp, 60);
    assert.strictEqual(h.state.shotsLeft, 0);
    assert.strictEqual(h.shoot({ hitType: 'MISS' }).reason, 'wrong_phase');
    h.step(15);
    assert.strictEqual(h.last(OP.GADGET_EVENT).data.stage, 'DETONATED');
    assert.strictEqual(victim.hp, 60, 'the grenade in the air does nothing more');
    h.until(() => h.state.phase === HIDING);
    assert.strictEqual(h.state.shooterId, victim.userId);
    assert.strictEqual(h.state.defenderId, shooter);
    assert.strictEqual(h.state.turnHit, false);
});

test('A barrel hurts by distance from where the defender really stands, and that ends the turn', () => {
    const h = duel();
    const s = h.defender.side, sign = s === 0 ? 1 : -1;      // barrel 0 is at (1.1, -12.4) on side 0
    h.move(1.1 * sign, 'STAND', 14.4);
    const d = Math.hypot(h.defender.x - 1.1 * sign, Math.abs(h.defender.z) - 12.4);
    h.shoot({ hitType: 'BARREL', barrelId: 'b' + s + '_0' });
    same(h.last(OP.BARREL_EXPLODE).data.playerDamages, [{ userId: h.defender.userId, damage: Math.round(60 * (1 - d / 4.2)), remainingHp: 100 - Math.round(60 * (1 - d / 4.2)) }]);
    h.step(20);
    assert.strictEqual(h.state.phase, HIDING);

    const g = duel();
    g.move(-4.5 * (g.defender.side === 0 ? 1 : -1), 'PRONE', 17.5);
    g.state.barrels.forEach(b => { if (b.barrelId !== 'b' + g.defender.side + '_0') b.exploded = true; });
    g.shoot({ hitType: 'BARREL', barrelId: 'b' + g.defender.side + '_0' });
    same(g.last(OP.BARREL_EXPLODE).data.playerDamages, [], 'far away is safe');
    assert.strictEqual(g.defender.stance, 'PRONE');
});

test('The defender walks freely in the zone but not through cover, and the shooter sees the depth', () => {
    const h = duel();
    const s = h.defender.side, sign = s === 0 ? 1 : -1;
    h.move(99, 'CROUCH', 99);
    same([h.defender.x, Math.abs(h.defender.z), h.defender.stance], [5, 17.5, 'CROUCH']);
    h.move(0, 'STAND', 2);
    assert(Math.abs(h.defender.z) >= 11.2);
    h.move(-2.8 * sign, 'STAND', 13.05);     // inside the tall wall
    assert(Math.abs(Math.abs(h.defender.z) - 13) >= 0.46, 'pushed out of the wall');
    h.move(-3, 'STAND', 16);
    assert.strictEqual(Math.abs(h.lastTo(OP.PLAYER_MOVE, h.state.shooterId).data.z), 16);
});

test('Rifles differ in bullets per turn', () => {
    const h = duel({}, HIDING);
    h.shooter.weaponId = 'rifle_viper'; h.defender.weaponId = 'rifle_breaker';
    h.until(() => h.state.phase === AIMING);
    const first = h.state.shotsLeft;
    h.state.shotsLeft = 1; h.shoot({ hitType: 'MISS' });
    h.until(() => h.state.phase === AIMING);
    same([first, h.state.shotsLeft], [3, 2], 'counted when the turn starts');
});

test('Gear: bought once for all heroes, chosen per slot, seen by the rival', () => {
    const nk = mockNk();
    newPlayer(nk, { coins: 1000, gems: 0 });
    assert.throws(() => rpc(nk, 'rpcBuyGear', { gearId: 'head_nope' }), fails('unknown gear'));
    assert.throws(() => rpc(nk, 'rpcBuyGear', { gearId: 'toString' }), fails('unknown gear'));
    assert.throws(() => rpc(nk, 'rpcWearGear', { characterId: 'rook', gear: 'head_field,,,' }), fails('gear not unlocked'));
    assert.strictEqual(rpc(nk, 'rpcBuyGear', { gearId: 'head_field' }).coins, 600);
    assert.throws(() => rpc(nk, 'rpcBuyGear', { gearId: 'head_field' }), fails('already owned'));
    assert.throws(() => rpc(nk, 'rpcWearGear', { characterId: 'ace', gear: 'head_field,,,' }), fails('character not unlocked'));
    same(rpc(nk, 'rpcWearGear', { characterId: 'rook', gear: 'head_field,none,head_field,none' }).gear, { rook: 'head_field,none,,' }, 'wrong slots and bare feet are dropped');
    const h = new Harness(mod, {});
    h.nk.storage['u1/player_loadout'] = nk.storage['p1/player_loadout'];
    h.nk.storage['u1/player_inventory'] = nk.storage['p1/player_inventory'];
    h.join('u1'); h.join('u2');
    same(h.last(OP.STATE_SYNC).data.players.map(p => p.gear), ['head_field,none,,', '']);
    rpc(nk, 'rpcBuyOutfit', { outfitId: 'rook:desert' });
    same(rpc(nk, 'rpcWearOutfit', { outfitId: 'rook:desert' }).gear, {}, 'a new outfit is worn complete');
});

test('Outfits: bought per hero, worn per hero; profile items must be earned', () => {
    const nk = mockNk();
    newPlayer(nk, { coins: 400, gems: 0 });
    assert.throws(() => rpc(nk, 'rpcBuyOutfit', { outfitId: 'rook:nope' }), fails('unknown outfit'));
    assert.throws(() => rpc(nk, 'rpcBuyOutfit', { outfitId: 'ace:arctic' }), fails('character not unlocked'));
    assert.throws(() => rpc(nk, 'rpcWearOutfit', { outfitId: 'rook:arctic' }), fails('outfit not unlocked'));
    assert.strictEqual(rpc(nk, 'rpcBuyOutfit', { outfitId: 'rook:arctic' }).coins, 0);
    assert.throws(() => rpc(nk, 'rpcBuyOutfit', { outfitId: 'rook:arctic' }), fails('already owned'));
    same(rpc(nk, 'rpcWearOutfit', { outfitId: 'rook:arctic' }).outfits, { rook: 'arctic' });
    const h = new Harness(mod, {});
    h.nk.storage['u1/player_loadout'] = nk.storage['p1/player_loadout'];
    h.nk.storage['u1/player_inventory'] = nk.storage['p1/player_inventory'];
    h.join('u1'); h.join('u2');
    same(h.last(OP.STATE_SYNC).data.players.map(p => p.outfitId), ['arctic', 'original']);
    same(rpc(nk, 'rpcWearOutfit', { outfitId: 'rook:original' }).outfits, {});

    assert.throws(() => rpc(nk, 'rpcSetProfile', { frameId: 'gold' }), fails('frame not unlocked'));
    assert.throws(() => rpc(nk, 'rpcSetProfile', { titleId: 'duelist' }), fails('title not unlocked'));
    assert.throws(() => rpc(nk, 'rpcSetProfile', { avatarId: 'hero:ace' }), fails('picture not unlocked'));
    for (let i = 0; i < 10; i++) reward(nk, true, { headshots: 3, shots: 4, hits: 3, damage: 100 });
    const p = rpc(nk, 'rpcSetProfile', { frameId: 'silver', titleId: 'headhunter', bannerId: 'ember', avatarId: 'photo' });
    same([p.frameId, p.titleId, p.bannerId, p.avatarId, p.headshots, p.bestStreak], ['silver', 'headhunter', 'ember', 'photo', 30, 10]);
});

console.log(`${passed} passed${process.exitCode ? ', some FAILED' : ''}`);
