import { apiFetch, getToken, getSavedUser, saveSession, clearSession, connectLiveHub, disconnectLiveHub } from './api.js?v=5';
import { t, setLang, getLang, toggleLang, applyStaticTranslations } from './i18n.js?v=6';
import { icon, escapeHtml, showToast, closeDrawer, setMobileNav } from './ui-helpers.js?v=6';
import { renderAuthView } from './views/auth-view.js?v=6';
import { renderStudentView } from './views/student-view.js?v=6';
import { renderCoordinatorView } from './views/coordinator-view.js?v=6';
import { renderTechnicianView } from './views/technician-view.js?v=6';
import { renderAdminView } from './views/admin-view.js?v=6';

let currentUser = null;
let activeViewHandle = null;
let pendingQrToken = new URLSearchParams(window.location.search).get('qrToken') || '';
let adminSubMode = 'admin';

const appShellEl = document.getElementById('app-shell');
const mainEl = document.getElementById('main-content');
const userChipEl = document.getElementById('user-chip');
const logoutBtn = document.getElementById('logout-btn');
const livePill = document.getElementById('live-indicator');
const langBtn = document.getElementById('lang-toggle');
const themeBtn = document.getElementById('theme-toggle');

function renderThemeButton(theme) {
  themeBtn.innerHTML = theme === 'dark' ? icon('sun', 16) : icon('moon', 16);
  themeBtn.title = theme === 'dark' ? 'Switch to Light mode' : 'Switch to Dark mode';
}

function renderLogoutButton() {
  logoutBtn.innerHTML = `${icon('logout', 14)}<span>${escapeHtml(t('auth.logout'))}</span>`;
}

function initThemeAndLang() {
  const savedTheme = localStorage.getItem('cmr_theme') || 'light';
  document.documentElement.setAttribute('data-theme', savedTheme);
  renderThemeButton(savedTheme);

  setLang(getLang());
  langBtn.textContent = getLang().toUpperCase();
  renderLogoutButton();

  themeBtn.addEventListener('click', () => {
    const next = document.documentElement.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', next);
    localStorage.setItem('cmr_theme', next);
    renderThemeButton(next);
  });

  langBtn.addEventListener('click', () => {
    const next = toggleLang();
    langBtn.textContent = next.toUpperCase();
    renderLogoutButton();
    updateTopbarUser();
    if (activeViewHandle?.rerender) activeViewHandle.rerender();
    else renderCurrentRoute();
  });

  document.getElementById('drawer-close')?.addEventListener('click', closeDrawer);
  document.getElementById('drawer-backdrop')?.addEventListener('click', e => {
    if (e.target.id === 'drawer-backdrop') closeDrawer();
  });

  document.getElementById('qr-modal-close')?.addEventListener('click', () => {
    document.getElementById('qr-modal').classList.add('hidden');
  });
  document.getElementById('qr-modal')?.addEventListener('click', e => {
    if (e.target.id === 'qr-modal') document.getElementById('qr-modal').classList.add('hidden');
  });

  document.getElementById('lightbox-close')?.addEventListener('click', () => {
    document.getElementById('lightbox').classList.add('hidden');
  });
  document.getElementById('lightbox')?.addEventListener('click', e => {
    if (e.target.id === 'lightbox') document.getElementById('lightbox').classList.add('hidden');
  });

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape') {
      closeDrawer();
      document.getElementById('qr-modal')?.classList.add('hidden');
      document.getElementById('lightbox')?.classList.add('hidden');
    }
  });

  logoutBtn.addEventListener('click', async () => {
    try { await apiFetch('/api/auth/logout', { method: 'POST' }); } catch { /* ignore */ }
    await disconnectLiveHub();
    clearSession();
    currentUser = null;
    closeDrawer();
    setMobileNav([]);
    updateTopbarUser();
    renderCurrentRoute();
  });
}

function updateTopbarUser() {
  const role = currentUser?.role || 'Guest';
  document.documentElement.setAttribute('data-role', role);
  appShellEl.setAttribute('data-role', role);
  renderLogoutButton();
  if (!currentUser) {
    userChipEl.classList.add('hidden');
    logoutBtn.classList.add('hidden');
    livePill.classList.add('hidden');
    return;
  }
  const chipLabel = `${currentUser.fullName} · ${t(`role.${currentUser.role}`)}`;
  userChipEl.innerHTML = `<span class="user-role-dot"></span><span class="user-chip-text">${escapeHtml(chipLabel)}</span>`;
  userChipEl.title = chipLabel;
  userChipEl.classList.remove('hidden');
  logoutBtn.classList.remove('hidden');
  applyStaticTranslations();
}

async function handleMicrosoftCallbackHash() {
  const hash = window.location.hash || '';
  if (!hash.includes('sso_code=') && !hash.includes('sso_error=')) return;
  const params = new URLSearchParams(hash.slice(1));
  window.history.replaceState({}, document.title, window.location.pathname + window.location.search);

  const ssoError = params.get('sso_error');
  if (ssoError) {
    showToast(`Microsoft SSO error: ${ssoError}`, 'error');
    return;
  }
  const ssoCode = params.get('sso_code');
  if (ssoCode) {
    try {
      const loginData = await apiFetch('/api/auth/microsoft/exchange', {
        method: 'POST',
        body: { code: ssoCode }
      });
      saveSession(loginData);
      showToast(`${t('auth.loginBtn')}: ${loginData.fullName}`, 'success');
    } catch (ex) {
      showToast(ex.message, 'error');
    }
  }
}

async function startLiveUpdates() {
  await connectLiveHub({
    onStateChange: connected => {
      livePill.classList.toggle('hidden', !connected);
    },
    onRequestCreated: req => {
      showToast(`${req.ticketCode} (${req.buildingCode} · ${req.roomNumber})`, 'info');
      activeViewHandle?.onLiveUpdate?.();
    },
    onRequestUpdated: payload => {
      const req = payload?.request;
      const code = req?.ticketCode || '';
      const statusKey = req?.statusLabel || req?.status;
      if (code && statusKey) showToast(`${code} → ${t(`status.${statusKey}`)}`, 'info');
      activeViewHandle?.onLiveUpdate?.();
    },
    onStaleAlert: payload => {
      showToast(t('coord.staleBanner', { n: payload.staleCount }), 'warning');
      activeViewHandle?.onLiveUpdate?.();
    }
  });
}

async function renderCurrentRoute() {
  activeViewHandle = null;
  if (!currentUser) {
    await renderAuthView(mainEl, {
      pendingQrToken,
      onAuthenticated: async () => {
        currentUser = getSavedUser();
        updateTopbarUser();
        await startLiveUpdates();
        await renderCurrentRoute();
      }
    });
    return;
  }

  if (currentUser.role === 'Student') {
    activeViewHandle = await renderStudentView(mainEl, {
      user: currentUser,
      pendingQrToken,
      consumeQrToken: () => {
        pendingQrToken = '';
        if (window.location.search.includes('qrToken=')) {
          window.history.replaceState({}, document.title, window.location.pathname);
        }
      }
    });
  } else if (currentUser.role === 'Coordinator') {
    activeViewHandle = await renderCoordinatorView(mainEl, { user: currentUser });
  } else if (currentUser.role === 'Technician') {
    activeViewHandle = await renderTechnicianView(mainEl, { user: currentUser });
  } else if (currentUser.role === 'SuperAdmin') {
    const activeRole = adminSubMode === 'admin' ? 'SuperAdmin' : 'Coordinator';
    document.documentElement.setAttribute('data-role', activeRole);
    appShellEl.setAttribute('data-role', activeRole);
    mainEl.innerHTML = `
      <div class="tabs" style="margin-bottom:16px;">
        <button type="button" class="tab-btn ${adminSubMode === 'admin' ? 'active' : ''}" id="sa-mode-admin">${icon('settings', 15)}<span>${escapeHtml(t('admin.title'))}</span></button>
        <button type="button" class="tab-btn ${adminSubMode === 'coord' ? 'active' : ''}" id="sa-mode-coord">${icon('clipboard', 15)}<span>${escapeHtml(t('role.Coordinator'))}</span></button>
      </div>
      <div id="sa-host"></div>
    `;
    document.getElementById('sa-mode-admin').addEventListener('click', () => { adminSubMode = 'admin'; renderCurrentRoute(); });
    document.getElementById('sa-mode-coord').addEventListener('click', () => { adminSubMode = 'coord'; renderCurrentRoute(); });
    const host = document.getElementById('sa-host');
    activeViewHandle = adminSubMode === 'admin'
      ? await renderAdminView(host)
      : await renderCoordinatorView(host);
  }
}

async function boot() {
  initThemeAndLang();
  await handleMicrosoftCallbackHash();

  if (getToken()) {
    try {
      const me = await apiFetch('/api/auth/me');
      currentUser = me;
      updateTopbarUser();
      await startLiveUpdates();
    } catch {
      clearSession();
      currentUser = null;
    }
  }
  updateTopbarUser();
  await renderCurrentRoute();
}

boot();
