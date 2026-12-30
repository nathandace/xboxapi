'use strict';

const REFRESH_MS = 60 * 1000;
// Playing at 1 AM belongs to the evening before, so a day in the history runs from 5 AM to 5 AM
const DAY_STARTS_AT_HOUR = 5;

const DEVICE_NAMES = {
    Scarlett: 'Xbox Series X/S',
    XboxSeriesX: 'Xbox Series X',
    XboxSeriesS: 'Xbox Series S',
    XboxOne: 'Xbox One',
    Xbox360: 'Xbox 360',
    iOS: 'iPhone or iPad',
    Android: 'Android',
    Win32: 'Windows PC',
    WindowsOneCore: 'Windows PC',
    Mac: 'Mac'
};

const byId = id => document.getElementById(id);

let accounts = null;       // null until loaded
let family = null;         // The last answer received, kept on screen if a later check fails
let familyUnreachable = false;
let sessions = null;
let historyPerson = null;  // null means everyone
let currentSignIn = null;  // Flow id of the sign-in being polled
let notice = null;         // { text, bad } about the last thing the user did

// Builds an element. Text goes in as text, never as HTML, because gamertags and game names come from outside.
function el(tag, attributes, ...children) {
    const element = document.createElement(tag);
    for (const [name, value] of Object.entries(attributes || {})) {
        if (name === 'onclick') element.addEventListener('click', value);
        else if (value !== null && value !== undefined && value !== false) element.setAttribute(name, value === true ? '' : value);
    }
    element.append(...children.filter(child => child !== null && child !== undefined));
    return element;
}

async function api(url, options) {
    const response = await fetch(url, options);
    return response.json();
}

const deviceName = type => DEVICE_NAMES[type] || type;
const timeOf = date => date.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });

function ago(date) {
    const minutes = Math.floor((Date.now() - date) / 60000);
    if (minutes < 1) return 'just now';
    if (minutes < 60) return `${minutes} min ago`;
    if (minutes < 24 * 60) return `${Math.floor(minutes / 60)} hr ago`;
    return `${date.toLocaleDateString([], { month: 'short', day: 'numeric' })} at ${timeOf(date)}`;
}

function timeRange(session) {
    const start = timeOf(session.start);
    const end = session.ongoing ? 'now' : timeOf(session.end);
    return start === end ? start : `${start} – ${end}`;
}

function duration(milliseconds) {
    const minutes = Math.max(1, Math.round(milliseconds / 60000));
    const hours = Math.floor(minutes / 60);
    return [hours ? `${hours} hr` : null, minutes % 60 || !hours ? `${minutes % 60} min` : null].filter(Boolean).join(' ');
}

// ---- Loading

async function refresh() {
    try {
        const latest = await api('/xbox/family');
        if (!Array.isArray(latest.members)) throw new Error('Unexpected answer');
        family = latest;
        familyUnreachable = false;
    } catch (error) {
        console.error('Could not load the family:', error);
        familyUnreachable = true;
    }

    // After the family, because that check is what finds out whether a sign-in still works
    await Promise.all([loadAccounts(), loadHistory()]);
    render();
}

async function loadAccounts() {
    try {
        const latest = await api('/api/users');
        if (Array.isArray(latest)) accounts = latest;
    } catch (error) {
        console.error('Could not load accounts:', error);
    }
}

async function loadHistory() {
    try {
        const latest = await api(`/xbox/history?days=${byId('historyDays').value}`);
        if (latest.success) sessions = latest.sessions;
    } catch (error) {
        console.error('Could not load history:', error);
    }
}

// ---- Rendering

function render() {
    const firstRun = accounts !== null && accounts.length === 0;
    byId('welcome').hidden = !firstRun || currentSignIn !== null;
    renderSummary(firstRun);
    renderAlerts();
    renderFamily();
    renderHistory(firstRun);
    renderAccounts();
}

function setText(element, text) {
    // Screen readers announce a live region again even when the same text is written
    if (element.textContent !== text) element.textContent = text;
}

function renderSummary(firstRun) {
    const playing = family ? family.members.filter(member => member.game) : [];
    let text;
    if (firstRun) text = 'Xbox Family';
    else if (!family) text = "Can't check Xbox right now";
    else if (playing.length === 1) text = `${playing[0].gamertag} is playing ${playing[0].game}`;
    else if (playing.length > 1) text = `${playing.length} people are playing`;
    else text = family.success ? 'Nobody is playing right now' : "Can't check everyone right now";

    setText(byId('summary'), text);
    setText(byId('updated'), family && !firstRun ? `Checked at ${timeOf(new Date(family.timestamp))}. Updates every minute.` : '');
    byId('checkNow').hidden = firstRun;
}

function renderAlerts() {
    const alerts = [];
    if (notice) alerts.push(el('p', { class: notice.bad ? 'alert bad' : 'alert good' }, notice.text));

    const broken = (accounts || []).filter(account => account.needsSignIn);
    for (const account of broken) {
        alerts.push(el('div', { class: 'alert bad' },
            el('span', {}, `${account.gamertag} needs to sign in again. Until then, their family can't be checked.`),
            el('button', { type: 'button', onclick: startSignIn }, 'Sign in again')));
    }

    if (familyUnreachable) {
        alerts.push(el('p', { class: 'alert bad' }, family
            ? `Can't reach the Xbox app. This is what it knew at ${timeOf(new Date(family.timestamp))}.`
            : "Can't reach the Xbox app. Check that it's running."));
    } else if (family && !family.success && !broken.length) {
        alerts.push(el('p', { class: 'alert bad' }, `${family.error}. Some people may be missing.`));
    }

    const signature = alerts.map(alert => alert.textContent).join('|');
    if (byId('alerts').dataset.signature !== signature) {
        byId('alerts').dataset.signature = signature;
        byId('alerts').replaceChildren(...alerts);
    }
}

function renderFamily() {
    const members = family ? family.members : [];
    byId('family').hidden = members.length === 0;
    byId('familyList').replaceChildren(...members.map(member => {
        const online = member.state !== 'Offline';
        const device = member.deviceType ? deviceName(member.deviceType) : null;

        let title;
        let detail = null;
        if (member.game) {
            title = member.game;
            detail = [device, member.richPresence].filter(Boolean).join(' · ');
        } else if (online) {
            title = 'Not in a game';
            detail = device;
        } else if (member.lastSeen) {
            title = `Last seen ${ago(new Date(member.lastSeen))}`;
            detail = device;
        } else {
            title = 'No activity visible';
            detail = 'They may be offline, or their privacy settings may hide them from you.';
        }

        const status = member.game ? 'Playing' : online ? 'Online' : 'Offline';
        return el('li', { class: `person ${status.toLowerCase()}` },
            member.coverArtUrl
                ? el('img', { class: 'art', src: member.coverArtUrl, alt: '' })
                : el('span', { class: 'art', 'aria-hidden': 'true' }, member.gamertag.charAt(0).toUpperCase()),
            el('div', { class: 'who' },
                el('strong', {}, member.gamertag),
                el('span', { class: 'what' }, title),
                detail ? el('span', { class: 'quiet' }, detail) : null),
            el('span', { class: 'badge' }, status));
    }));
}

function dayKey(date) {
    const shifted = new Date(date);
    shifted.setHours(shifted.getHours() - DAY_STARTS_AT_HOUR);
    return new Date(shifted.getFullYear(), shifted.getMonth(), shifted.getDate()).getTime();
}

function dayName(key) {
    const today = dayKey(new Date());
    const yesterday = new Date(today);
    yesterday.setDate(yesterday.getDate() - 1);
    if (key === today) return 'Today';
    if (key === yesterday.getTime()) return 'Yesterday';
    return new Date(key).toLocaleDateString([], { weekday: 'long', month: 'short', day: 'numeric' });
}

// Time spent playing, counting overlapping sessions (a phone and a console, say) once
function timePlayed(list) {
    let total = 0;
    let reached = 0;
    for (const session of [...list].sort((a, b) => a.start - b.start)) {
        total += Math.max(0, session.end - Math.max(session.start, reached));
        reached = Math.max(reached, session.end);
    }
    return total;
}

function groupBy(list, key) {
    const groups = new Map();
    for (const item of list) {
        const value = key(item);
        if (!groups.has(value)) groups.set(value, []);
        groups.get(value).push(item);
    }
    return groups;
}

function renderHistory(firstRun) {
    byId('history').hidden = firstRun || sessions === null;
    if (sessions === null) return;

    const people = [...new Set([...(family ? family.members : []).map(m => m.gamertag), ...sessions.map(s => s.gamertag)])].sort();
    if (historyPerson && !people.includes(historyPerson)) historyPerson = null;

    const chips = byId('historyPeople');
    if (chips.dataset.people !== people.join('|')) {
        chips.dataset.people = people.join('|');
        chips.replaceChildren(...[null, ...people].map(person =>
            el('button', { type: 'button', 'data-person': person || '', onclick: () => { historyPerson = person; render(); } }, person || 'Everyone')));
    }
    for (const chip of chips.children) chip.setAttribute('aria-pressed', String(chip.dataset.person === (historyPerson || '')));

    const shown = sessions
        .filter(session => !historyPerson || session.gamertag === historyPerson)
        .map(session => ({ ...session, start: new Date(session.start), end: new Date(session.end) }));

    if (!shown.length) {
        byId('historyDaysList').replaceChildren(el('p', { class: 'quiet' },
            'No games recorded for this period. Play is only recorded while this app is running.'));
        return;
    }

    const days = [...groupBy(shown, session => dayKey(session.start))].sort((a, b) => b[0] - a[0]);
    byId('historyDaysList').replaceChildren(...days.map(([key, daySessions]) =>
        el('div', { class: 'day' },
            el('h3', {}, dayName(key)),
            ...[...groupBy(daySessions, session => session.gamertag)].sort((a, b) => a[0].localeCompare(b[0])).map(([person, list]) => {
                const ongoing = list.some(session => session.ongoing);
                const last = new Date(Math.max(...list.map(session => session.end)));
                return el('div', { class: 'day-person' },
                    el('div', { class: 'day-total' },
                        el('strong', {}, person),
                        el('span', {}, `${duration(timePlayed(list))}, `, el('b', {}, ongoing ? 'still playing' : `stopped at ${timeOf(last)}`))),
                    el('ul', {}, ...list.map(session => el('li', {},
                        el('span', { class: 'times' }, timeRange(session)),
                        el('span', {}, session.game, session.deviceType ? el('span', { class: 'quiet' }, ` on ${deviceName(session.deviceType)}`) : null)))));
            }))));
}

function renderAccounts() {
    if (accounts === null) return;

    const signature = JSON.stringify(accounts.map(a => [a.username, a.gamertag, a.needsSignIn]));
    const list = byId('accountList');
    if (list.dataset.signature === signature) return;
    list.dataset.signature = signature;

    list.replaceChildren(...accounts.map((account, index) => {
        const duplicate = accounts.findIndex(other => other.gamertag === account.gamertag) < index;
        const label = account.username === account.gamertag ? null : `Saved as ${account.username}`;
        return el('li', { class: 'account' },
            el('div', { class: 'who' },
                el('strong', {}, account.gamertag),
                label ? el('span', { class: 'quiet' }, label) : null,
                duplicate ? el('span', { class: 'quiet' }, 'This is the same Xbox account as another one here, so you can remove it.') : null,
                account.needsSignIn ? el('span', { class: 'warn' }, 'Needs to sign in again') : el('span', { class: 'quiet' }, 'Signed in')),
            el('button', { type: 'button', class: 'danger', 'aria-label': `Remove ${account.username}`, onclick: () => removeAccount(account) }, 'Remove'));
    }));
}

// ---- Accounts

async function startSignIn() {
    // Opened before the request, because browsers block windows that open after a wait
    const signInWindow = window.open('', 'xboxauth', 'width=500,height=650');
    notice = null;
    currentSignIn = null;

    let signIn;
    try {
        const answer = await api('/auth/device', { method: 'POST' });
        if (!answer.success) throw new Error(answer.error);
        signIn = answer.data;
    } catch (error) {
        signInWindow?.close();
        notice = { bad: true, text: `Couldn't start signing in: ${error.message}` };
        render();
        return;
    }

    const link = `${signIn.verificationUri}?otc=${encodeURIComponent(signIn.userCode)}`;
    currentSignIn = signIn.flowId;
    byId('signInCode').textContent = signIn.userCode;
    byId('signInLink').href = link;
    byId('signIn').hidden = false;
    render();
    byId('signIn').scrollIntoView({ block: 'nearest' });
    if (signInWindow) {
        signInWindow.opener = null;
        signInWindow.location = link;
    }

    try {
        const account = await waitForSignIn(signIn);
        if (!account) return; // Cancelled, or replaced by another sign-in
        notice = { text: `Signed in as ${account.gamertag}.` };
    } catch (error) {
        notice = { bad: true, text: `Sign-in didn't finish: ${error.message}` };
    }

    endSignIn();
    await refresh();
}

async function waitForSignIn(signIn) {
    while (true) {
        await new Promise(resolve => setTimeout(resolve, signIn.interval * 1000));
        if (currentSignIn !== signIn.flowId) return null;

        const answer = await api(`/auth/device/poll?flowId=${encodeURIComponent(signIn.flowId)}`, { method: 'POST' });
        if (currentSignIn !== signIn.flowId) return null;
        if (!answer.success) throw new Error(answer.error);
        if (answer.data.status === 'complete') return answer.data;
    }
}

function endSignIn() {
    currentSignIn = null;
    byId('signIn').hidden = true;
    render();
}

async function removeAccount(account) {
    if (!confirm(`Remove ${account.username}? Anyone seen only through this account will no longer be monitored. History is kept.`)) return;

    try {
        const answer = await api(`/api/users/${encodeURIComponent(account.username)}`, { method: 'DELETE' });
        notice = answer.success ? { text: `Removed ${account.username}.` } : { bad: true, text: answer.error };
    } catch (error) {
        notice = { bad: true, text: `Couldn't remove ${account.username}: ${error.message}` };
    }
    await refresh();
}

// ---- Cover art

async function loadCoverArt() {
    try {
        const answer = await api('/api/config');
        byId('giantBombApiKey').value = answer.data?.giantBombApiKey || '';
        byId('coverArtStatus').textContent = answer.data?.enableCoverArt ? 'Cover art is on.' : 'Cover art is off.';
    } catch (error) {
        byId('coverArtStatus').textContent = "Couldn't load this setting.";
    }
}

async function saveCoverArt(event) {
    event.preventDefault();
    const status = byId('coverArtStatus');
    status.textContent = 'Saving…';
    try {
        const answer = await api('/api/config', {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ giantBombApiKey: byId('giantBombApiKey').value.trim() || null })
        });
        if (!answer.success) throw new Error(answer.error);
        status.textContent = answer.data.enableCoverArt ? 'Saved. Cover art is on.' : 'Saved. Cover art is off.';
    } catch (error) {
        status.textContent = `Couldn't save: ${error.message}`;
    }
}

// ---- Start

for (const button of document.querySelectorAll('[data-sign-in]')) button.addEventListener('click', startSignIn);
byId('cancelSignIn').addEventListener('click', endSignIn);
byId('checkNow').addEventListener('click', refresh);
byId('historyDays').addEventListener('change', async () => { await loadHistory(); render(); });
byId('coverArtForm').addEventListener('submit', saveCoverArt);

// Nothing to update while nobody is looking, but catch up at once when they come back
setInterval(() => { if (!document.hidden) refresh(); }, REFRESH_MS);
document.addEventListener('visibilitychange', () => { if (!document.hidden) refresh(); });

refresh();
loadCoverArt();
