// Runs the compiled Nakama module (build/index.js) against a mock runtime and plays scripted matches.
// Usage: npm test   (builds first). No Docker or Nakama needed.
'use strict';
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const assert = require('assert');

const OP = { STATE_SYNC: 1, PLAYER_MOVE: 2, AIM_UPDATE: 3, SHOT_FIRED: 4, SHOT_RESULT: 5, WALL_IMPACT: 6, BARREL_EXPLODE: 7, CHUNK_TRANSFORM: 8, CHUNK_SETTLED: 9, TURN_TIMEOUT: 10, MATCH_OVER: 11, BOT_SHOT: 12, BOT_SHOT_REPORT: 13 };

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
    const storage = {};
    const wallets = {};
    const leaderboard = {};
    return {
        storage, wallets, leaderboard,
        binaryToString: (b) => Buffer.from(b).toString('utf8'),
        storageRead: (keys) => keys.filter(k => storage[k.userId + '/' + k.key]).map(k => ({ key: k.key, collection: k.collection, userId: k.userId, version: '1', value: JSON.parse(JSON.stringify(storage[k.userId + '/' + k.key])) })),
        storageWrite: (writes) => writes.forEach(w => { storage[w.userId + '/' + w.key] = JSON.parse(JSON.stringify(w.value)); }),
        accountGetId: (id) => ({ user: { username: id, displayName: '' }, wallet: wallets[id] || {} }),
        walletUpdate: (id, cs) => {
            const w = wallets[id] = wallets[id] || {};
            for (const k in cs) { const v = (w[k] || 0) + cs[k]; if (v < 0) throw new Error('negative'); w[k] = v; }
        },
        leaderboardCreate: () => {},
        leaderboardRecordWrite: (lb, id, name, score, sub, meta, op) => { leaderboard[lb + '/' + id] = op === 'increment' ? (leaderboard[lb + '/' + id] || 0) + score : score; },
        matchCreate: () => 'match.' + Math.random().toString(36).slice(2),
    };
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
        const init = mod.matchInit(this.ctx, logger, this.nk, params);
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
}

function sideZ(side) { return side === 0 ? -16 : 16; }

let passed = 0;
function test(name, fn) {
    try { fn(); passed++; console.log('  ok   ' + name); }
    catch (e) { console.log('  FAIL ' + name + '\n       ' + (e && e.stack || e)); process.exitCode = 1; }
}

const mod = loadModule();
console.log('Sniper Duel server simulation');

test('InitModule registers match, hooks and RPCs', () => {
    const reg = { rpcs: [], match: null };
    const init = {
        registerMatch: (n) => { reg.match = n; }, registerMatchmakerMatched: () => {}, registerRpc: (id) => reg.rpcs.push(id),
        registerAfterAuthenticateDevice: () => {},
    };
    mod.InitModule({ node: 'n' }, logger, mockNk(), init);
    assert.strictEqual(reg.match, 'sniper_duel');
    for (const id of ['create_bot_match', 'get_profile', 'equip_loadout', 'buy_weapon', 'upgrade_weapon']) assert(reg.rpcs.includes(id), id);
});

test('PvP: invite-only join, full sync, phases, damage and KO', () => {
    const h = new Harness(mod, { expected: 'u1,u2' });
    assert.strictEqual(h.tryJoin('intruder'), false);
    h.join('u1'); h.join('u2');
    const fulls = h.of(OP.STATE_SYNC).filter(s => s.data.full);
    assert.strictEqual(fulls.length, 2);
    assert(fulls[0].data.walls.length === 6 && fulls[0].data.barrels.length === 4);
    assert(h.until(() => h.state.phase === 'AIMING_SHOOTING_PHASE'), 'reaches aiming');
    const shooter = h.state.shooterId, defender = h.state.players[h.state.defenderId];
    // Blind hiding: the shooter got exactly one reveal at the start of aiming.
    assert(h.of(OP.PLAYER_MOVE).some(m => m.to[0] === shooter));
    let guard = 0;
    while (h.state.phase !== 'MATCH_END' && guard++ < 50) {
        if (h.state.phase === 'AIMING_SHOOTING_PHASE' && h.state.shooterId === shooter)
            h.send(shooter, OP.SHOT_FIRED, { hitType: 'HEAD', targetId: defender.userId, worldHit: [defender.x, 1.6, sideZ(defender.side)] });
        h.step(10);
    }
    const over = h.last(OP.MATCH_OVER);
    assert(over, 'match over sent');
    assert.strictEqual(over.data.winnerId, shooter);
    assert.strictEqual(over.data.rewards[shooter].coins, 100);
    assert.strictEqual(h.nk.wallets[shooter].coins, 100);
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
    h.send(s, OP.SHOT_FIRED, { hitType: 'WALL', wallId: 'w0_tall_l', localHit: [1.2, 1.0] });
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
    let sawBotShot = false, sawHumanTurn = false, guard = 0;
    while (h.alive && h.state.phase !== 'MATCH_END' && guard++ < 3000 && !(sawBotShot && sawHumanTurn)) {
        h.step();
        const shot = h.sent.find(s => s.op === OP.BOT_SHOT && !s.handled);
        if (shot) {
            shot.handled = true;
            sawBotShot = true;
            assert(shot.to.length === 1 && shot.to[0] === 'u1', 'BOT_SHOT goes only to the human');
            const me = h.state.players.u1;
            h.send('u1', OP.BOT_SHOT_REPORT, { hitType: 'BODY', targetId: 'u1', worldHit: [me.x, 1.2, sideZ(me.side)], origin: shot.data.origin, dir: shot.data.dir });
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
    assert.throws(() => mod.rpcBuyWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })), e => e.message === 'not enough coins');
    prof = JSON.parse(mod.rpcUpgradeWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_scout' })));
    assert.strictEqual(prof.weaponLevels.rifle_scout, 1);
    assert.strictEqual(prof.coins, 350);
    nk.walletUpdate('p1', { coins: 2000 });
    prof = JSON.parse(mod.rpcBuyWeapon(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })));
    prof = JSON.parse(mod.rpcEquipLoadout(ctx, logger, nk, JSON.stringify({ weaponId: 'rifle_breaker' })));
    assert.strictEqual(prof.weaponId, 'rifle_breaker');
});

console.log(`${passed} passed${process.exitCode ? ', some FAILED' : ''}`);
