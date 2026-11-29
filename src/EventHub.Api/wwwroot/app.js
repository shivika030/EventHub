/* EventHub SPA – vanilla JS, role-based UI, talks to the ASP.NET Core API (/api). */
const CATEGORIES = ['Conference', 'Workshop', 'Webinar', 'Training', 'Hackathon', 'Cultural'];
const state = {
  token: localStorage.getItem('token'),
  user: JSON.parse(localStorage.getItem('user') || 'null'),
  view: 'events',
  editing: null,      // event being edited in Manage view
  attendeesFor: null  // {event, rows}
};

const $ = (s) => document.querySelector(s);
const esc = (v) => String(v ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const isStaff = () => state.user && ['SuperAdmin', 'Organiser'].includes(state.user.role);
const isAdmin = () => state.user && state.user.role === 'SuperAdmin';
const parseUtc = (s) => new Date(/[zZ]|[+-]\d\d:\d\d$/.test(s) ? s : s + 'Z');
const fmt = (s) => parseUtc(s).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
const toLocalInput = (s) => {
  const d = parseUtc(s), p = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
};
const badge = (s) => `<span class="badge ${esc(s)}">${esc(s)}</span>`;

function toast(msg, isError = false) {
  const t = $('#toast');
  t.textContent = msg;
  t.className = isError ? 'err' : '';
  clearTimeout(toast.t);
  toast.t = setTimeout(() => t.classList.add('hidden'), 3500);
}

async function api(path, { method = 'GET', body } = {}) {
  const headers = { 'Content-Type': 'application/json' };
  if (state.token) headers.Authorization = 'Bearer ' + state.token;
  const res = await fetch('/api' + path, { method, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
  if (res.status === 204) return null;
  let data = null;
  try { data = await res.json(); } catch { /* empty body */ }
  if (!res.ok) {
    if (res.status === 401 && state.token) { logout(false); throw new Error('Session expired. Please log in again.'); }
    throw new Error((data && (data.message || data.title)) || `Request failed (${res.status})`);
  }
  return data;
}

function setSession(auth) {
  state.token = auth.token;
  state.user = auth.user;
  localStorage.setItem('token', auth.token);
  localStorage.setItem('user', JSON.stringify(auth.user));
}
function logout(show = true) {
  state.token = null; state.user = null;
  localStorage.removeItem('token'); localStorage.removeItem('user');
  $('#notif-panel').classList.add('hidden');
  go('events');
  if (show) toast('Logged out');
}

// ---------------- navigation ----------------
function go(view) { state.view = view; state.editing = null; state.attendeesFor = null; render(); }

function renderChrome() {
  const items = [['events', 'Events']];
  if (state.user) items.push(['bookings', 'My Bookings']);
  if (isStaff()) items.push(['manage', 'Manage Events'], ['dashboard', 'Dashboard']);
  if (isAdmin()) items.push(['users', 'Users']);
  if (state.user) items.push(['profile', 'Profile']);
  $('#nav').innerHTML = items.map(([v, l]) => `<button class="${state.view === v ? 'active' : ''}" data-act="nav" data-view="${v}">${l}</button>`).join('');
  $('#userbox').innerHTML = state.user
    ? `<button class="secondary small" data-act="notifs">🔔 <span id="ncount"></span></button>
       <span class="muted">${esc(state.user.fullName)} · <b>${esc(state.user.role)}</b></span>
       <button class="secondary small" data-act="logout">Logout</button>`
    : `<button class="small" data-act="nav" data-view="login">Login / Register</button>`;
  if (state.user) refreshNotifCount();
}

async function render() {
  renderChrome();
  const app = $('#app');
  try {
    const views = { events: viewEvents, login: viewAuth, bookings: viewBookings, manage: viewManage, dashboard: viewDashboard, users: viewUsers, profile: viewProfile };
    if (['bookings', 'manage', 'dashboard', 'users', 'profile'].includes(state.view) && !state.user) state.view = 'login';
    app.innerHTML = await (views[state.view] || viewEvents)();
  } catch (e) { app.innerHTML = `<div class="panel">⚠️ ${esc(e.message)}</div>`; }
}

// ---------------- views ----------------
async function viewEvents() {
  const q = $('#q')?.value || '', cat = $('#cat')?.value || '';
  const events = await api(`/events?search=${encodeURIComponent(q)}&category=${encodeURIComponent(cat)}`);
  const cards = events.map((e) => `
    <div class="card">
      <span class="tag">${esc(e.category)}</span>
      <h3>${esc(e.title)}</h3>
      <p class="muted">🗓 ${fmt(e.startTime)} → ${fmt(e.endTime)}<br>📍 ${esc(e.venue)}<br>👤 ${esc(e.organiserName)}</p>
      <p>${esc(e.description)}</p>
      <p><b>${Math.max(e.seatsLeft, 0)}</b> / ${e.capacity} seats left${e.waitlistCount ? ` · ${e.waitlistCount} on waitlist` : ''}</p>
      ${state.user ? `<button data-act="book" data-id="${e.id}">${e.seatsLeft > 0 ? 'Book seat' : 'Join waitlist'}</button>` : '<span class="muted">Login to book</span>'}
    </div>`).join('');
  return `<h2>Upcoming events</h2>
    <div class="toolbar">
      <input id="q" placeholder="Search events…" value="${esc(q)}" />
      <select id="cat"><option value="">All categories</option>${CATEGORIES.map((c) => `<option ${c === cat ? 'selected' : ''}>${c}</option>`).join('')}</select>
      <button data-act="search">Search</button>
    </div>
    <div class="grid">${cards || '<p class="muted">No events found.</p>'}</div>`;
}

function viewAuth() {
  return `<div class="panel auth">
    <h2>Login</h2>
    <form id="login-form">
      <label>Email</label><input name="email" type="email" required />
      <label>Password</label><input name="password" type="password" required />
      <p><button>Login</button></p>
    </form>
    <p class="muted">Demo: participant@eventhub.com / Participant@123 · organiser@eventhub.com / Organiser@123 · admin@eventhub.com / Admin@123</p>
    <hr>
    <h2>Create account</h2>
    <form id="register-form">
      <label>Full name</label><input name="fullName" required />
      <label>Email</label><input name="email" type="email" required />
      <label>Password (min 8, letters + numbers)</label><input name="password" type="password" required />
      <p><button class="secondary">Register as Participant</button></p>
    </form>
    <hr>
    <h2>Forgot password</h2>
    <form id="forgot-form">
      <label>Email</label><input name="email" type="email" required />
      <p><button class="secondary">Get reset token</button></p>
    </form>
    <form id="reset-form" class="hidden">
      <label>Reset token</label><input name="token" required />
      <label>New password</label><input name="newPassword" type="password" required />
      <p><button>Reset password</button></p>
    </form>
  </div>`;
}

async function viewBookings() {
  const rows = await api('/bookings/mine');
  const body = rows.map((b) => `<tr>
      <td>${esc(b.eventTitle)}</td><td>${fmt(b.eventStart)}</td><td>${badge(b.status)}</td><td>${fmt(b.createdAt)}</td>
      <td>${b.status !== 'Cancelled' && parseUtc(b.eventStart) > new Date() ? `<button class="danger small" data-act="cancel-booking" data-id="${b.id}">Cancel</button>` : ''}</td>
    </tr>`).join('');
  return `<h2>My bookings</h2><table><tr><th>Event</th><th>Starts</th><th>Status</th><th>Booked on</th><th></th></tr>${body || '<tr><td colspan="5" class="muted">No bookings yet.</td></tr>'}</table>`;
}

async function viewManage() {
  const events = await api('/events/manage');
  const e = state.editing;
  const form = `<div class="panel" style="margin-bottom:18px">
    <h2>${e ? 'Edit event' : 'Create event'}</h2>
    <form id="event-form">
      <label>Title</label><input name="title" required value="${esc(e?.title)}" />
      <label>Description</label><textarea name="description" rows="2">${esc(e?.description)}</textarea>
      <div class="row">
        <div><label>Category</label><select name="category">${CATEGORIES.map((c) => `<option ${e?.category === c ? 'selected' : ''}>${c}</option>`).join('')}</select></div>
        <div><label>Venue</label><input name="venue" value="${esc(e?.venue)}" /></div>
        <div><label>Capacity</label><input name="capacity" type="number" min="1" required value="${e?.capacity ?? 50}" /></div>
      </div>
      <div class="row">
        <div><label>Starts</label><input name="start" type="datetime-local" required value="${e ? toLocalInput(e.startTime) : ''}" /></div>
        <div><label>Ends</label><input name="end" type="datetime-local" required value="${e ? toLocalInput(e.endTime) : ''}" /></div>
      </div>
      <p><button>${e ? 'Save changes' : 'Create (as draft)'}</button> ${e ? '<button type="button" class="secondary" data-act="nav" data-view="manage">Cancel edit</button>' : ''}</p>
    </form></div>`;
  const rows = events.map((ev) => `<tr>
      <td><b>${esc(ev.title)}</b><br><span class="muted">${fmt(ev.startTime)} · ${esc(ev.organiserName)}</span></td>
      <td>${badge(ev.status)}</td>
      <td>${ev.confirmedCount}/${ev.capacity}${ev.waitlistCount ? ` (+${ev.waitlistCount} waiting)` : ''}</td>
      <td>
        ${['Draft', 'Published'].includes(ev.status) ? `<button class="secondary small" data-act="edit-event" data-id="${ev.id}">Edit</button>` : ''}
        ${ev.status === 'Draft' ? `<button class="ok small" data-act="publish" data-id="${ev.id}">Publish</button>` : ''}
        <button class="secondary small" data-act="attendees" data-id="${ev.id}">Attendees</button>
        ${['Draft', 'Published'].includes(ev.status) ? `<button class="danger small" data-act="cancel-event" data-id="${ev.id}">Cancel event</button>` : ''}
        <button class="danger small" data-act="delete-event" data-id="${ev.id}">Delete</button>
      </td></tr>`).join('');
  state.cache = events;
  let attendees = '';
  if (state.attendeesFor) {
    const a = state.attendeesFor;
    attendees = `<div class="panel" style="margin-top:18px"><h2>Attendees – ${esc(a.event.title)}</h2>
      <table><tr><th>Name</th><th>Email</th><th>Status</th><th>Checked in</th></tr>
      ${a.rows.map((r) => `<tr><td>${esc(r.fullName)}</td><td>${esc(r.email)}</td><td>${badge(r.status)}</td>
        <td>${r.status === 'Confirmed' ? `<input type="checkbox" style="width:auto" ${r.checkedIn ? 'checked' : ''} data-act="checkin" data-id="${r.bookingId}" />` : '—'}</td></tr>`).join('') || '<tr><td colspan="4" class="muted">No registrations yet.</td></tr>'}
      </table></div>`;
  }
  return `${form}<table><tr><th>Event</th><th>Status</th><th>Seats</th><th>Actions</th></tr>${rows || '<tr><td colspan="4" class="muted">No events yet.</td></tr>'}</table>${attendees}`;
}

async function viewDashboard() {
  const d = await api('/reports/dashboard');
  const stat = (n, l) => `<div class="card stat"><b>${n}</b>${l}</div>`;
  const maxCat = Math.max(1, ...d.bookingsByCategory.map((x) => x.count));
  return `<h2>Dashboard</h2>
    <div class="stats">
      ${stat(d.totalEvents, 'Events')}${stat(d.publishedEvents, 'Published')}${stat(d.confirmedBookings, 'Confirmed bookings')}
      ${stat(d.waitlistedBookings, 'Waitlisted')}${stat(d.cancelledBookings, 'Cancelled')}${stat(d.fillRatePercent + '%', 'Seat fill rate')}
      ${d.totalUsers != null ? stat(d.totalUsers, 'Users') : ''}
    </div>
    <div class="row">
      <div class="panel"><h3>Top events (confirmed seats)</h3>
        ${d.topEvents.map((t) => `<p>${esc(t.title)} <span class="muted">${t.confirmed}/${t.capacity}</span>
          <div class="bar"><div style="width:${t.capacity ? Math.min(100, (t.confirmed * 100) / t.capacity) : 0}%"></div></div></p>`).join('') || '<p class="muted">No data</p>'}
      </div>
      <div class="panel"><h3>Bookings by category</h3>
        ${d.bookingsByCategory.map((c) => `<p>${esc(c.label)} <span class="muted">${c.count}</span>
          <div class="bar"><div style="width:${(c.count * 100) / maxCat}%"></div></div></p>`).join('') || '<p class="muted">No data</p>'}
      </div>
      <div class="panel"><h3>Events by status</h3>
        ${d.eventsByStatus.map((s) => `<p>${badge(s.label)} ${s.count}</p>`).join('') || '<p class="muted">No data</p>'}
      </div>
    </div>`;
}

async function viewUsers() {
  const users = await api('/users');
  return `<h2>Users &amp; roles</h2><table><tr><th>Name</th><th>Email</th><th>Role</th></tr>
    ${users.map((u) => `<tr><td>${esc(u.fullName)}</td><td>${esc(u.email)}</td><td>
      <select data-act="role" data-id="${u.id}" ${u.id === state.user.id ? 'disabled' : ''}>
        ${['Participant', 'Organiser', 'SuperAdmin'].map((r) => `<option ${u.role === r ? 'selected' : ''}>${r}</option>`).join('')}
      </select></td></tr>`).join('')}</table>`;
}

async function viewProfile() {
  const me = await api('/auth/me');
  return `<div class="panel auth"><h2>My profile</h2>
    <form id="profile-form">
      <label>Email</label><input value="${esc(me.email)}" disabled />
      <label>Role</label><input value="${esc(me.role)}" disabled />
      <label>Full name</label><input name="fullName" required value="${esc(me.fullName)}" />
      <p><button>Update profile</button></p>
    </form></div>`;
}

// ---------------- notifications ----------------
async function refreshNotifCount() {
  try {
    const list = await api('/notifications');
    const n = list.filter((x) => !x.isRead).length;
    const el = $('#ncount');
    if (el) el.textContent = n ? n : '';
    state.notifs = list;
  } catch { /* ignore */ }
}
function showNotifs() {
  const p = $('#notif-panel');
  if (!p.classList.contains('hidden')) { p.classList.add('hidden'); return; }
  const list = state.notifs || [];
  p.innerHTML = `<b>Notifications</b> <button class="secondary small" data-act="read-all">Mark all read</button>` +
    (list.map((n) => `<div class="notif ${n.isRead ? '' : 'unread'}">${esc(n.message)}<br><span class="muted">${fmt(n.createdAt)}</span></div>`).join('') || '<p class="muted">Nothing yet.</p>');
  p.classList.remove('hidden');
}

// ---------------- actions (click delegation) ----------------
const actions = {
  nav: ({ view }) => go(view),
  logout: () => logout(),
  search: () => render(),
  notifs: () => showNotifs(),
  'read-all': async () => { await api('/notifications/read-all', { method: 'POST' }); await refreshNotifCount(); $('#notif-panel').classList.add('hidden'); },
  book: async ({ id }) => {
    const b = await api('/bookings', { method: 'POST', body: { eventId: Number(id) } });
    toast(b.status === 'Confirmed' ? '✅ Booking confirmed!' : '⏳ Event full – you are on the waitlist.');
    render();
  },
  'cancel-booking': async ({ id }) => {
    if (!confirm('Cancel this booking?')) return;
    await api('/bookings/' + id, { method: 'DELETE' }); toast('Booking cancelled'); render();
  },
  'edit-event': ({ id }) => { state.editing = state.cache.find((e) => e.id === Number(id)); render(); window.scrollTo(0, 0); },
  publish: async ({ id }) => { await api(`/events/${id}/publish`, { method: 'POST' }); toast('Event published'); render(); },
  'cancel-event': async ({ id }) => {
    if (!confirm('Cancel this event? All bookings will be cancelled.')) return;
    await api(`/events/${id}/cancel`, { method: 'POST' }); toast('Event cancelled'); render();
  },
  'delete-event': async ({ id }) => {
    if (!confirm('Delete this event?')) return;
    await api('/events/' + id, { method: 'DELETE' }); toast('Event deleted'); render();
  },
  attendees: async ({ id }) => {
    const event = state.cache.find((e) => e.id === Number(id));
    state.attendeesFor = { event, rows: await api('/bookings/event/' + id) };
    render();
  },
  checkin: async ({ id }, el) => { await api(`/bookings/${id}/checkin?attended=${el.checked}`, { method: 'POST' }); toast('Attendance updated'); },
  role: async ({ id }, el) => { await api(`/users/${id}/role`, { method: 'PUT', body: { role: el.value } }); toast('Role updated'); }
};

async function dispatch(act, dataset, el) {
  try { await actions[act]?.(dataset, el); } catch (e) { toast(e.message, true); }
}
document.addEventListener('click', (ev) => {
  const el = ev.target.closest('[data-act]');
  if (!el || el.tagName === 'SELECT' || (el.tagName === 'INPUT' && el.type === 'checkbox')) return;
  dispatch(el.dataset.act, el.dataset, el);
});
document.addEventListener('change', (ev) => {
  const el = ev.target.closest('[data-act]');
  if (el && (el.tagName === 'SELECT' || el.type === 'checkbox')) dispatch(el.dataset.act, el.dataset, el);
});

// ---------------- forms ----------------
document.addEventListener('submit', async (ev) => {
  ev.preventDefault();
  const f = ev.target, v = Object.fromEntries(new FormData(f));
  try {
    if (f.id === 'login-form') { setSession(await api('/auth/login', { method: 'POST', body: v })); toast('Welcome back!'); go('events'); }
    else if (f.id === 'register-form') { setSession(await api('/auth/register', { method: 'POST', body: v })); toast('Account created'); go('events'); }
    else if (f.id === 'forgot-form') {
      const r = await api('/auth/forgot-password', { method: 'POST', body: v });
      toast(r.message);
      const reset = $('#reset-form');
      reset.classList.remove('hidden');
      if (r.resetToken) reset.elements.token.value = r.resetToken; // demo only – normally e-mailed
      state.resetEmail = v.email;
    } else if (f.id === 'reset-form') {
      await api('/auth/reset-password', { method: 'POST', body: { email: state.resetEmail, token: v.token, newPassword: v.newPassword } });
      toast('Password updated – please log in'); f.classList.add('hidden');
    } else if (f.id === 'profile-form') {
      const u = await api('/auth/me', { method: 'PUT', body: v });
      state.user = { ...state.user, fullName: u.fullName }; localStorage.setItem('user', JSON.stringify(state.user));
      toast('Profile updated'); render();
    } else if (f.id === 'event-form') {
      const body = {
        title: v.title, description: v.description, category: v.category, venue: v.venue,
        capacity: Number(v.capacity), startTime: new Date(v.start).toISOString(), endTime: new Date(v.end).toISOString()
      };
      if (state.editing) await api('/events/' + state.editing.id, { method: 'PUT', body });
      else await api('/events', { method: 'POST', body });
      toast(state.editing ? 'Event updated' : 'Event created as draft');
      state.editing = null; render();
    }
  } catch (e) { toast(e.message, true); }
});

render();
