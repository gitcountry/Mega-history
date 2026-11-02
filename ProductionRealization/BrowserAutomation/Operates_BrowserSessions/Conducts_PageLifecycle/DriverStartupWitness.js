//◆ Lets one starting Playwright driver prove its own exact identity to the provider that caused it.
//◆ Best-known arts: authenticated self-announcement; one-time secret over an exclusive create.
//◇ Minimal sufficiency: one require hook, Node builtins only; no server, proxy, launcher or retry.
//◆ This file is a byte-pinned asset of Conducts_PageLifecycle, not a component: it holds no Mega
//◆  permission, the architecture guard does not judge it, and its bytes are checked by the build and the stage.
//◆ Node 18 or later: it uses fs.watch's signal option, a global AbortController and process.ppid.
//◆ It runs only in a process that is this provider's own expected driver: the expected host parent, the
//◆  pinned cli.js as argv[1] and run-driver as argv[2] must all match, or it returns having done nothing. Any
//◆  other role is not driver authority.
//◆ It never faults the process it witnesses. Every path, including the secret's own generation and the
//◆  whole challenge answer, is guarded, because an uncaught throw from a require hook ends Node at startup and
//◆  one from a watch callback ends the running driver. A witness that cannot do its work leaves the driver
//◆  unidentified, which its owner reports as owed; it never ends or falsely completes the driver.
//◇ An unrecoverable fatal, a Node out-of-memory abort for instance, is not catchable here and is not
//◇  claimed to be: it too leaves the driver unidentified rather than falsely exited.
//◆ The inherited admission values are cleared from this process immediately after the purpose check,
//◆  before the watcher is armed and before anything can be spawned, so no descendant of this driver inherits
//◆  the hook or the admission plan on any path, the losing-announcer and collision paths included. Everything
//◆  afterwards reads the local plan.
//◆ Order is load-bearing. The watcher is armed before the announce and the challenge is also read once
//◆  directly, so a challenge already present, or one whose change notification is coalesced or lost, is still
//◆  answered. The watcher is non-persistent and bounded, so it never keeps this process alive after the SDK
//◆  closes its stdin, and it is released on an answer, on a lost announce and on its bound.
//◆ The secret is minted here and delivered exactly once through an exclusive create, so a process that
//◆  loses that create never learns it and cannot answer for this identity.
//◇ A lost exclusive create is recorded rather than retried: two announcers are unresolved custody for the
//◇  provider to report, never a race this file resolves by overwriting.

(function () {
    try {
        var admission = process.env.MEGA_PW_WITNESS;
        if (!admission) return;

        var fs = require('fs');
        var path = require('path');
        var crypto = require('crypto');

        var plan;
        try { plan = JSON.parse(admission); } catch (parseFailure) { return; }
        if (!plan || typeof plan.dir !== 'string' || typeof plan.cli !== 'string' ||
            typeof plan.ppid !== 'number' || typeof plan.boundMs !== 'number') return;

        //◆ purpose: this provider's own expected driver, by parent, pinned entry script and role.
        if (process.ppid !== plan.ppid) return;
        var entry = process.argv[1];
        if (typeof entry !== 'string' || path.resolve(entry) !== path.resolve(plan.cli)) return;
        if (process.argv[2] !== 'run-driver') return;

        //◆ cleared here, before arming or announcing, so every later exit is already clear.
        try {
            if (typeof plan.priorNodeOptions === 'string') process.env.NODE_OPTIONS = plan.priorNodeOptions;
            else delete process.env.NODE_OPTIONS;
            delete process.env.MEGA_PW_WITNESS;
        } catch (ignored) { }

        var answered = false;
        var secret = null;
        var controller = new AbortController();
        var watcher = null;
        var bound = null;

        function release() {
            if (bound !== null) { try { clearTimeout(bound); } catch (ignored) { } bound = null; }
            if (watcher !== null) { try { watcher.close(); } catch (ignored) { } watcher = null; }
            try { controller.abort(); } catch (ignored) { }
        }

        function respond() {
            try {
                if (answered || secret === null) return;
                var challenge;
                try { challenge = JSON.parse(fs.readFileSync(path.join(plan.dir, 'challenge.json'), 'utf8')); }
                catch (unreadable) { return; }
                if (!challenge || typeof challenge.nonce !== 'string' || typeof challenge.value !== 'string') return;
                var proof = crypto.createHmac('sha256', secret)
                    .update(String(process.pid) + '|' + challenge.nonce + '|' + challenge.value)
                    .digest('hex');
                try {
                    fs.writeFileSync(path.join(plan.dir, 'response.json'),
                        JSON.stringify({ pid: process.pid, mac: proof }), { flag: 'wx' });
                } catch (refused) { return; }
                answered = true;
                release();
            } catch (unexpected) {
                //◆ never throws into the driver's watch callback; the owner reports an unidentified driver.
                try { release(); } catch (ignored) { }
            }
        }

        //◆ armed before the announce: a challenge written between the two is not missed.
        try { watcher = fs.watch(plan.dir, { persistent: false, signal: controller.signal }, respond); }
        catch (unwatchable) { return; }
        try {
            bound = setTimeout(release, plan.boundMs);
            if (bound && typeof bound.unref === 'function') bound.unref();
        } catch (unbounded) { release(); return; }

        try { secret = crypto.randomBytes(32).toString('hex'); }
        catch (unavailable) { release(); return; }

        try {
            fs.writeFileSync(path.join(plan.dir, 'announce.json'), JSON.stringify({
                pid: process.pid,
                ppid: process.ppid,
                execPath: process.execPath,
                secret: secret
            }), { flag: 'wx' });
        } catch (taken) {
            try {
                fs.writeFileSync(path.join(plan.dir, 'collision-' + process.pid + '.json'),
                    JSON.stringify({ pid: process.pid, execPath: process.execPath }), { flag: 'wx' });
            } catch (ignored) { }
            release();
            return;
        }

        //◆ one direct read, so an already-present challenge needs no notification.
        respond();
    } catch (unexpected) {
        //◆ never throws out of a require hook; an unwitnessed driver is its owner's owed answer.
    }
})();
