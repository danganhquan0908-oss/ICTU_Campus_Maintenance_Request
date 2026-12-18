import { apiFetch } from '../api.js?v=5';
import { t, pickLocalized } from '../i18n.js?v=6';
import { icon, escapeHtml, showToast, openQrModal, setMobileNav, renderSkeletonCards } from '../ui-helpers.js?v=6';

export async function renderAdminView(container) {
  setMobileNav([]);
  let tab = 'rooms';
  let buildings = [], rooms = [], teams = [], categories = [], users = [];

  async function refreshAll() {
    container.innerHTML = renderSkeletonCards(3);
    const [b, r, tm, c, u] = await Promise.all([
      apiFetch('/api/catalogs/buildings'),
      apiFetch('/api/catalogs/rooms'),
      apiFetch('/api/catalogs/teams'),
      apiFetch('/api/catalogs/categories'),
      apiFetch('/api/catalogs/users')
    ]);
    buildings = b || [];
    rooms = r || [];
    teams = tm || [];
    categories = c || [];
    users = u || [];
    draw();
  }

  function draw() {
    const tabIconMap = { rooms: 'building', teams: 'wrench', categories: 'layers', users: 'users' };
    container.innerHTML = `
      <div class="workspace-shell">
        <aside class="side-rail">
          <div class="rail-header">
            <div class="rail-title">${icon('settings', 16)}<span>${escapeHtml(t('admin.title'))}</span></div>
            <div class="rail-sub">${escapeHtml(t('admin.sub'))}</div>
          </div>
          <button type="button" class="rail-item ${tab === 'rooms' ? 'active' : ''}" data-adm-tab="rooms">
            <span class="rail-item-label">${icon('building', 15)}<span>${escapeHtml(t('admin.tabRooms'))}</span></span>
            <span class="rail-count">${rooms.length}</span>
          </button>
          <button type="button" class="rail-item ${tab === 'teams' ? 'active' : ''}" data-adm-tab="teams">
            <span class="rail-item-label">${icon('wrench', 15)}<span>${escapeHtml(t('admin.tabTeams'))}</span></span>
            <span class="rail-count">${teams.length}</span>
          </button>
          <button type="button" class="rail-item ${tab === 'categories' ? 'active' : ''}" data-adm-tab="categories">
            <span class="rail-item-label">${icon('layers', 15)}<span>${escapeHtml(t('admin.tabCategories'))}</span></span>
            <span class="rail-count">${categories.length}</span>
          </button>
          <button type="button" class="rail-item ${tab === 'users' ? 'active' : ''}" data-adm-tab="users">
            <span class="rail-item-label">${icon('users', 15)}<span>${escapeHtml(t('admin.tabUsers'))}</span></span>
            <span class="rail-count">${users.length}</span>
          </button>
        </aside>

        <section style="min-width:0;">
          <div class="section-header">
            <h2 class="card-title" style="margin:0;">${icon(tabIconMap[tab] || 'settings', 17)}<span>${escapeHtml(t(`admin.tab${tab.charAt(0).toUpperCase() + tab.slice(1)}`))}</span></h2>
            <button id="adm-refresh" type="button" class="btn btn-outline btn-sm">${icon('refresh', 14)}<span>${escapeHtml(t('common.refresh'))}</span></button>
          </div>
          <div id="adm-body">${renderTabHtml()}</div>
        </section>
      </div>
    `;

    document.getElementById('adm-refresh')?.addEventListener('click', refreshAll);
    container.querySelectorAll('[data-adm-tab]').forEach(btn => {
      btn.addEventListener('click', () => { tab = btn.getAttribute('data-adm-tab'); draw(); });
    });

    wireForms();
  }

  function renderTabHtml() {
    if (tab === 'rooms') {
      return `
        <div class="form-grid" style="margin-bottom:14px;">
          <div class="card">
            <h3 class="card-title">${icon('plus', 15)}<span>${escapeHtml(t('admin.addBuilding'))}</span></h3>
            <form id="adm-building-form">
              <div class="field"><label>${escapeHtml(t('admin.colCode'))}</label><input id="ab-code" class="input mono" required placeholder="C7" /></div>
              <div class="field"><label>${escapeHtml(t('admin.colName'))}</label><input id="ab-name" class="input" required placeholder="Giảng đường C7" /></div>
              <button class="btn btn-primary btn-sm" type="submit">${icon('check', 14)}<span>${escapeHtml(t('common.save'))}</span></button>
            </form>
          </div>
          <div class="card">
            <h3 class="card-title">${icon('plus', 15)}<span>${escapeHtml(t('admin.addRoom'))}</span></h3>
            <form id="adm-room-form">
              <div class="field"><label>${escapeHtml(t('student.building'))}</label>
                <select id="ar-building" class="select" required>
                  ${buildings.map(b => `<option value="${b.id}">${escapeHtml(b.code)} — ${escapeHtml(b.name)}</option>`).join('')}
                </select>
              </div>
              <div class="form-grid">
                <div class="field"><label>${escapeHtml(t('admin.colRoomNum'))}</label><input id="ar-num" class="input mono" required placeholder="203" /></div>
                <div class="field"><label>${escapeHtml(t('admin.colFloor'))}</label><input id="ar-floor" type="number" class="input mono" value="2" /></div>
              </div>
              <button class="btn btn-primary btn-sm" type="submit">${icon('check', 14)}<span>${escapeHtml(t('common.save'))}</span></button>
            </form>
          </div>
        </div>
        <div class="card table-wrap" style="padding:0;">
          <table class="data-table">
            <thead><tr><th>${escapeHtml(t('admin.colRoom'))}</th><th>${escapeHtml(t('admin.colFloor'))}</th><th>${escapeHtml(t('admin.colType'))}</th><th>${escapeHtml(t('admin.colQr'))}</th><th>${escapeHtml(t('admin.colActions'))}</th></tr></thead>
            <tbody>
              ${rooms.map(r => `
                <tr>
                  <td class="nowrap"><span class="room-signage compact">${escapeHtml(r.buildingCode)} · ${escapeHtml(r.roomNumber)}</span></td>
                  <td class="num nowrap">${r.floor}</td>
                  <td class="nowrap">${escapeHtml(r.roomType)}</td>
                  <td class="mono nowrap">${escapeHtml(r.qrToken)}</td>
                  <td class="nowrap">
                    <div class="action-row">
                      <button type="button" class="btn btn-primary btn-sm" data-poster-room-id="${r.id}">${icon('printer', 14)}<span>${escapeHtml(t('admin.posterBtn'))}</span></button>
                      <a href="/?qrToken=${encodeURIComponent(r.qrToken)}" class="btn btn-outline btn-sm">${icon('externalLink', 13)}<span>${escapeHtml(t('admin.testQrLink'))}</span></a>
                    </div>
                  </td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>
      `;
    }

    if (tab === 'teams') {
      return `
        <div class="card" style="margin-bottom:14px;">
          <h3 class="card-title">${icon('plus', 15)}<span>${escapeHtml(t('admin.addTeam'))}</span></h3>
          <form id="adm-team-form" class="form-grid">
            <div class="field"><label>${escapeHtml(t('admin.colCode'))}</label><input id="at-code" class="input mono" required placeholder="TEAM-HVAC" /></div>
            <div class="field"><label>${escapeHtml(t('admin.colNameVi'))}</label><input id="at-name" class="input" required /></div>
            <div class="field"><label>${escapeHtml(t('admin.colNameEn'))}</label><input id="at-name-en" class="input" required /></div>
            <div class="field"><label>${escapeHtml(t('admin.colDesc'))}</label><input id="at-desc" class="input" /></div>
            <div class="field full"><button class="btn btn-primary btn-sm" type="submit">${icon('check', 14)}<span>${escapeHtml(t('common.save'))}</span></button></div>
          </form>
        </div>
        <div class="card table-wrap" style="padding:0;">
          <table class="data-table">
            <thead><tr><th>${escapeHtml(t('admin.colCode'))}</th><th>${escapeHtml(t('admin.colTeam'))}</th><th>${escapeHtml(t('admin.colTechs'))}</th></tr></thead>
            <tbody>
              ${teams.map(tm => `
                <tr>
                  <td class="mono nowrap">${escapeHtml(tm.code)}</td>
                  <td><strong>${escapeHtml(pickLocalized(tm.name, tm.nameEn))}</strong><div class="muted">${escapeHtml(tm.description || '')}</div></td>
                  <td>${(tm.technicians || []).map(x => escapeHtml(x.fullName)).join(', ') || '—'}</td>
                </tr>
              `).join('')}
            </tbody>
          </table>
        </div>
      `;
    }

    if (tab === 'categories') {
      return `
        <div class="card" style="margin-bottom:14px;">
          <h3 class="card-title">${icon('plus', 15)}<span>${escapeHtml(t('admin.addCategory'))}</span></h3>
          <form id="adm-cat-form" class="form-grid">
            <div class="field"><label>${escapeHtml(t('admin.colCode'))}</label><input id="ac-code" class="input mono" required /></div>
            <div class="field"><label>${escapeHtml(t('admin.colNameVi'))}</label><input id="ac-name" class="input" required /></div>
            <div class="field"><label>${escapeHtml(t('admin.colNameEn'))}</label><input id="ac-name-en" class="input" required /></div>
            <div class="field full"><button class="btn btn-primary btn-sm" type="submit">${icon('check', 14)}<span>${escapeHtml(t('common.save'))}</span></button></div>
          </form>
        </div>
        <div class="card table-wrap" style="padding:0;">
          <table class="data-table">
            <thead><tr><th>${escapeHtml(t('admin.colCode'))}</th><th>${escapeHtml(t('admin.colNameVi'))}</th><th>${escapeHtml(t('admin.colNameEn'))}</th></tr></thead>
            <tbody>
              ${categories.map(c => `<tr><td class="mono nowrap">${escapeHtml(c.code)}</td><td>${escapeHtml(c.name)}</td><td>${escapeHtml(c.nameEn)}</td></tr>`).join('')}
            </tbody>
          </table>
        </div>
      `;
    }

    return `
      <div class="card" style="margin-bottom:14px;">
        <h3 class="card-title">${icon('plus', 15)}<span>${escapeHtml(t('admin.addUser'))}</span></h3>
        <form id="adm-user-form" class="form-grid">
          <div class="field"><label>${escapeHtml(t('admin.colCode'))}</label><input id="au-code" class="input mono" required placeholder="TECH-INFRA-01" /></div>
          <div class="field"><label>${escapeHtml(t('auth.fullName'))}</label><input id="au-name" class="input" required /></div>
          <div class="field"><label>Email</label><input id="au-email" type="email" class="input" /></div>
          <div class="field"><label>${escapeHtml(t('admin.colRole'))}</label>
            <select id="au-role" class="select">
              <option value="Coordinator">${escapeHtml(t('role.Coordinator'))}</option>
              <option value="Technician">${escapeHtml(t('role.Technician'))}</option>
              <option value="SuperAdmin">${escapeHtml(t('role.SuperAdmin'))}</option>
            </select>
          </div>
          <div class="field"><label>${escapeHtml(t('admin.colTeamForTech'))}</label>
            <select id="au-team" class="select">
              <option value="">${escapeHtml(t('admin.colNone'))}</option>
              ${teams.map(tm => `<option value="${tm.id}">${escapeHtml(pickLocalized(tm.name, tm.nameEn))}</option>`).join('')}
            </select>
          </div>
          <div class="field"><label>${escapeHtml(t('admin.colPassword'))}</label><input id="au-pass" type="password" class="input" required /></div>
          <div class="field full"><button class="btn btn-primary btn-sm" type="submit">${icon('check', 14)}<span>${escapeHtml(t('common.save'))}</span></button></div>
        </form>
      </div>
      <div class="card table-wrap" style="padding:0;">
        <table class="data-table">
          <thead><tr><th>${escapeHtml(t('admin.colCode'))}</th><th>${escapeHtml(t('auth.fullName'))}</th><th>${escapeHtml(t('admin.colRole'))}</th><th>${escapeHtml(t('admin.colTeam'))}</th><th>Email</th></tr></thead>
          <tbody>
            ${users.map(u => `
              <tr>
                <td class="mono nowrap">${escapeHtml(u.accountCode)}</td>
                <td class="nowrap">${escapeHtml(u.fullName)}</td>
                <td class="nowrap"><span class="badge status-Assigned">${escapeHtml(t(`role.${u.role}`))}</span></td>
                <td>${escapeHtml(u.maintenanceTeamName || '—')}</td>
                <td>${escapeHtml(u.email || '—')}</td>
              </tr>
            `).join('')}
          </tbody>
        </table>
      </div>
    `;
  }

  function wireForms() {
    container.querySelectorAll('[data-poster-room-id]').forEach(btn => {
      btn.addEventListener('click', () => {
        const room = rooms.find(r => String(r.id) === btn.getAttribute('data-poster-room-id'));
        if (room) openQrModal(room);
      });
    });

    document.getElementById('adm-building-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch('/api/catalogs/buildings', {
          method: 'POST',
          body: { code: document.getElementById('ab-code').value.trim(), name: document.getElementById('ab-name').value.trim() }
        });
        showToast(t('admin.createdBuilding'), 'success');
        refreshAll();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    document.getElementById('adm-room-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch('/api/catalogs/rooms', {
          method: 'POST',
          body: {
            buildingId: Number(document.getElementById('ar-building').value),
            roomNumber: document.getElementById('ar-num').value.trim(),
            floor: Number(document.getElementById('ar-floor').value) || 1
          }
        });
        showToast(t('admin.createdRoom'), 'success');
        refreshAll();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    document.getElementById('adm-team-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch('/api/catalogs/teams', {
          method: 'POST',
          body: {
            code: document.getElementById('at-code').value.trim(),
            name: document.getElementById('at-name').value.trim(),
            nameEn: document.getElementById('at-name-en').value.trim(),
            description: document.getElementById('at-desc').value.trim() || null
          }
        });
        showToast(t('admin.createdTeam'), 'success');
        refreshAll();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    document.getElementById('adm-cat-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch('/api/catalogs/categories', {
          method: 'POST',
          body: {
            code: document.getElementById('ac-code').value.trim(),
            name: document.getElementById('ac-name').value.trim(),
            nameEn: document.getElementById('ac-name-en').value.trim()
          }
        });
        showToast(t('admin.createdCategory'), 'success');
        refreshAll();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    document.getElementById('adm-user-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        const teamVal = document.getElementById('au-team').value;
        await apiFetch('/api/catalogs/users', {
          method: 'POST',
          body: {
            accountCode: document.getElementById('au-code').value.trim(),
            fullName: document.getElementById('au-name').value.trim(),
            email: document.getElementById('au-email').value.trim() || null,
            role: document.getElementById('au-role').value,
            maintenanceTeamId: teamVal ? Number(teamVal) : null,
            password: document.getElementById('au-pass').value
          }
        });
        showToast(t('admin.createdUser'), 'success');
        refreshAll();
      } catch (ex) { showToast(ex.message, 'error'); }
    });
  }

  await refreshAll();

  return {
    onLiveUpdate: () => {},
    rerender: () => draw()
  };
}
