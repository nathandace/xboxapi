'use strict';

const REFRESH_MS = 60 * 1000;
// Playing at 1 AM belongs to the evening before, so a day in the history runs from 5 AM to 5 AM
const DAY_STARTS_AT_HOUR = 5;
// A shorter break than this counts as playing, as it does when the app records history
const BREAK_MS = 10 * 60 * 1000;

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
const openRows = new Set(); // History rows showing their exact times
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

async function checkNow() {
    const button = byId('checkNow');
    button.setAttribute('aria-busy', 'true');
    button.textContent = 'Checking…';
    // Answers often come back too fast to notice, so show for a moment that something happened
    await Promise.all([refresh(), new Promise(resolve => setTimeout(resolve, 600))]);
    button.removeAttribute('aria-busy');
    button.textContent = 'Check now';
}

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
        if (latest.success) {
            sessions = latest.sessions.map(session => ({
                ...session,
                start: new Date(session.start),
                end: session.ongoing ? new Date() : new Date(session.end)
            }));
        }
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
    else if (playing.length === 1) text = `${playing[0].gamertag} is playing`;
    else if (playing.length > 1) text = `${playing.length} people are playing`;
    else text = family.success ? 'Nobody is playing right now' : "Can't check everyone right now";

    setText(byId('summary'), text);
    document.title = playing.length === 1 ? `${playing[0].gamertag}: ${playing[0].game}`
        : playing.length ? `${playing.length} playing` : 'Xbox Family';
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
    const playing = members.filter(member => member.game);
    const others = members.filter(member => !member.game);
    byId('now').hidden = playing.length === 0;
    byId('nowList').replaceChildren(...playing.map(renderPlaying));
    byId('family').hidden = others.length === 0;
    byId('familyList').replaceChildren(...others.map(renderOther));
}

function renderPlaying(member) {
    const since = sittingStart(member.gamertag);
    const today = playedToday(member.gamertag);
    const sitting = since && new Date() - since;
    const detail = [member.deviceType && deviceName(member.deviceType), member.richPresence].filter(Boolean).join(' · ');

    return el('li', { class: 'now person' },
        firstImage('backdrop', [member.coverArtUrl], ''),
        firstImage('art', [member.coverArtUrl, member.profilePicUrl], initial(member.gamertag)),
        el('div', {},
            el('strong', { class: 'name' }, firstImage('avatar', [member.profilePicUrl], ''), el('span', {}, member.gamertag)),
            el('span', { class: 'what' }, member.game),
            el('span', { class: 'quiet' }, detail)),
        el('div', { class: 'numbers' },
            since ? el('p', { class: 'time' },
                el('b', {}, duration(sitting)),
                el('span', { class: 'quiet' }, `since ${timeOf(since)}`,
                    today - sitting > BREAK_MS ? `, ${duration(today)} today` : '')) : null,
            member.totalGamerscore ? el('div', { class: 'score' },
                el('div', { class: 'meter', 'aria-hidden': 'true' },
                    el('span', { style: `width: ${Math.min(100, 100 * member.currentGamerscore / member.totalGamerscore)}%` })),
                el('span', { class: 'quiet' }, `${member.currentGamerscore.toLocaleString()} of ${member.totalGamerscore.toLocaleString()} gamerscore`)) : null));
}

function renderOther(member) {
    const online = member.state !== 'Offline';
    const device = member.deviceType ? ` on ${deviceName(member.deviceType)}` : '';
    const today = playedToday(member.gamertag);
    const text = online ? `Online${device}, not in a game`
        : member.lastSeen ? `Last seen ${ago(new Date(member.lastSeen))}${device}`
        : 'No activity visible. They may be offline, or their privacy settings may hide them from you.';

    return el('li', { class: online ? 'person online' : 'person' },
        firstImage('art', [member.profilePicUrl], initial(member.gamertag)),
        el('div', { class: 'who' }, el('strong', {}, member.gamertag), el('span', { class: 'quiet' }, text)),
        today ? el('p', { class: 'today' }, el('b', {}, duration(today)), el('span', { class: 'quiet' }, 'played today')) : null);
}

const initial = (gamertag, className = 'art') => el('span', { class: className, 'aria-hidden': 'true' }, gamertag.charAt(0).toUpperCase());

// When someone sat down to play, across changes of game. Null if the recorder hasn't seen them yet.
function sittingStart(gamertag) {
    const mine = (sessions || []).filter(session => session.gamertag === gamertag).sort((a, b) => b.end - a.end);
    if (!mine.some(session => session.ongoing)) return null;

    let start = mine[0].start;
    for (const session of mine) {
        if (session.end >= start - BREAK_MS && session.start < start) start = session.start;
    }
    return start;
}

function playedToday(gamertag) {
    const today = dayKey(new Date());
    return timePlayed((sessions || []).filter(session => session.gamertag === gamertag && dayKey(session.start) === today));
}

// The first of these images that loads, or the fallback if none do
function firstImage(className, urls, fallback) {
    const [url, ...others] = urls.filter(Boolean);
    if (!url) return fallback;

    const image = el('img', { class: className, src: url, alt: '', decoding: 'sync' });
    image.addEventListener('error', () => image.replaceWith(firstImage(className, others, fallback)));
    return image;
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

// Time spent playing, counting overlapping sessions (a phone and a console, say) once, and short breaks as playing
function timePlayed(list) {
    let total = 0;
    let reached = null;
    for (const session of [...list].sort((a, b) => a.start - b.start)) {
        const from = reached !== null && session.start - reached <= BREAK_MS ? reached : session.start;
        total += Math.max(0, session.end - from);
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

    const people = [...new Set(sessions.map(session => session.gamertag))].sort((a, b) => a.localeCompare(b));
    if (historyPerson && !people.includes(historyPerson)) historyPerson = null;

    const pictures = new Map((family ? family.members : []).map(member => [member.gamertag, member.profilePicUrl]));
    const chips = byId('historyPeople');
    chips.hidden = people.length < 2;
    const signature = JSON.stringify(people.map(person => [person, pictures.get(person)]));
    if (chips.dataset.signature !== signature) {
        chips.dataset.signature = signature;
        chips.replaceChildren(...[null, ...people].map(person =>
            el('button', { type: 'button', 'data-person': person || '', onclick: () => { historyPerson = person; render(); } },
                person ? firstImage('avatar', [pictures.get(person)], initial(person, 'avatar')) : null, person || 'Everyone')));
    }
    for (const chip of chips.children) chip.setAttribute('aria-pressed', String(chip.dataset.person === (historyPerson || '')));

    const list = byId('historyDaysList');
    const shown = sessions.filter(session => !historyPerson || session.gamertag === historyPerson);
    if (!shown.length) {
        list.replaceChildren(el('p', { class: 'quiet' },
            'No games recorded for this period. Play is only recorded while this app is running.'));
        return;
    }

    // Rebuilding the rows would drop the keyboard focus every minute
    const focused = document.activeElement?.closest('.played')?.dataset.key;
    byId('tip').hidden = true;
    const days = [...groupBy(shown, session => dayKey(session.start))].sort((a, b) => b[0] - a[0]);
    list.replaceChildren(...days.map(([key, daySessions]) => renderDay(key, daySessions)));
    if (focused) [...list.querySelectorAll('.played')].find(row => row.dataset.key === focused)?.firstChild.focus({ preventScroll: true });
}

function renderDay(key, daySessions) {
    // Built from clock hours, because a day is 23 or 25 hours long when the clocks change
    const atHour = hour => { const date = new Date(key); date.setHours(hour); return date; };
    const from = atHour(DAY_STARTS_AT_HOUR);
    const to = atHour(24 + DAY_STARTS_AT_HOUR);
    const percent = time => Math.min(100, Math.max(0, 100 * (time - from) / (to - from)));
    const midnight = percent(atHour(24));

    return el('div', { class: 'day' },
        el('div', { class: 'day-head' },
            el('h3', {}, dayName(key)),
            el('div', { class: 'hours', 'aria-hidden': 'true' },
                ...[[6, '6 AM'], [12, 'Noon'], [18, '6 PM'], [24, 'Midnight']].map(([hour, label]) =>
                    el('span', { style: `left: ${percent(atHour(hour))}%` }, label)))),
        ...[...groupBy(daySessions, session => session.gamertag)].sort((a, b) => a[0].localeCompare(b[0])).map(([person, list]) => {
            const ongoing = list.some(session => session.ongoing);
            const last = new Date(Math.max(...list.map(session => session.end)));
            const rowKey = `${key} ${person}`;
            const row = el('details', { class: 'played', 'data-key': rowKey, open: openRows.has(rowKey) },
                el('summary', {},
                    el('strong', { class: 'name' }, el('span', {}, person)),
                    el('div', { class: 'track', 'aria-hidden': 'true' },
                        el('i', { class: 'night', style: `left: ${midnight}%; right: 0` }),
                        ...[12, 18, 24].map(hour => el('i', { class: 'tick', style: `left: ${percent(atHour(hour))}%` })),
                        ...list.map(session => renderBar(session, percent))),
                    el('span', { class: 'total' },
                        el('b', {}, duration(timePlayed(list))),
                        el('span', { class: 'quiet' }, ongoing ? 'still playing' : `until ${timeOf(last)}`)),
                    el('span', { class: 'games quiet' }, [...new Set(list.map(session => session.game))].join(', '))),
                el('ul', {}, ...list.map(session => el('li', {},
                    el('span', { class: 'times' }, timeRange(session)),
                    el('span', {}, session.game, session.deviceType ? el('span', { class: 'quiet' }, ` on ${deviceName(session.deviceType)}`) : null)))));
            row.addEventListener('toggle', () => { if (row.open) openRows.add(rowKey); else openRows.delete(rowKey); });
            return row;
        }));
}

function renderBar(session, percent) {
    const left = percent(session.start);
    const bar = el('i', { class: 'bar', style: `left: min(${left}%, 100% - 5px); width: ${percent(session.end) - left}%` });
    const tip = byId('tip');
    bar.addEventListener('pointermove', event => {
        if (event.pointerType !== 'mouse') return; // A tap opens the row, which lists the same times
        tip.replaceChildren(el('b', {}, timeRange(session)), el('span', {}, session.game));
        tip.hidden = false;
        tip.style.left = `${Math.min(event.clientX + 12, innerWidth - tip.offsetWidth - 8)}px`;
        tip.style.top = `${event.clientY - tip.offsetHeight - 12}px`;
    });
    bar.addEventListener('pointerleave', () => { tip.hidden = true; });
    return bar;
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

// ---- Light and dark

function labelTheme() {
    const label = document.documentElement.dataset.theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode';
    byId('theme').title = label;
    byId('theme').setAttribute('aria-label', label);
}

function switchTheme() {
    const theme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
    // Back to what the device uses means following the device again
    if (theme === (deviceTheme.matches ? 'dark' : 'light')) localStorage.removeItem('theme');
    else localStorage.setItem('theme', theme);
    applyTheme();
    labelTheme();
}

// ---- Start

byId('theme').addEventListener('click', switchTheme);
deviceTheme.addEventListener('change', () => { applyTheme(); labelTheme(); });
labelTheme();
for (const button of document.querySelectorAll('[data-sign-in]')) button.addEventListener('click', startSignIn);
byId('cancelSignIn').addEventListener('click', endSignIn);
byId('checkNow').addEventListener('click', checkNow);
byId('historyDays').addEventListener('change', async () => { await loadHistory(); render(); });

// Nothing to update while nobody is looking, but catch up at once when they come back
setInterval(() => { if (!document.hidden) refresh(); }, REFRESH_MS);
document.addEventListener('visibilitychange', () => { if (!document.hidden) refresh(); });

refresh();
